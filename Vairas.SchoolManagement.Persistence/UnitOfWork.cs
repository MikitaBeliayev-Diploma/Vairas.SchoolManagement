namespace Vairas.SchoolManagement.Persistence;

public sealed class UnitOfWork(SchoolDbContext db) : IUnitOfWork
{
    private bool writing;

    public Task<IUnitOfWorkTransaction> BeginTransactionAsync(Guid schoolId, bool write, CancellationToken ct)
    {
        return BeginAsync(schoolId, write, ct);
    }

    /// <summary>With no school set, the row-level security hides the rows of every school.</summary>
    public Task<IUnitOfWorkTransaction> BeginSharedTransactionAsync(bool write, CancellationToken ct)
    {
        return BeginAsync(Guid.Empty, write, ct);
    }

    /// <summary>
    /// The database clock can step back (time synchronisation). A command must never record a time earlier than the
    /// last recorded command of the school, or the period and ordering constraints reject an otherwise valid change.
    /// Under the lock of the school row a writing transaction holds, the last operation time is a stable floor.
    /// </summary>
    public Task<DateTimeOffset> NowAsync(CancellationToken ct)
    {
        return db
            .Database.SqlQueryRaw<DateTimeOffset>(
                writing
                    ? """
                    SELECT GREATEST(clock_timestamp(), COALESCE((SELECT max(GREATEST(requested_at, COALESCE(resolved_at, requested_at))) + interval '1 microsecond'
                        FROM school_operation WHERE school_id = NULLIF(current_setting('vairas.school_id', true), '')::uuid), '-infinity'::timestamptz)) AS "Value"
                    """
                    : """SELECT clock_timestamp() AS "Value" """
            )
            .SingleAsync(ct);
    }

    /// <summary>
    /// The statements below have no equivalent in EF Core, so they stay raw SQL. All of them last until the
    /// transaction ends.
    /// </summary>
    private async Task<IUnitOfWorkTransaction> BeginAsync(Guid schoolId, bool write, CancellationToken ct)
    {
        var transaction = await db.Database.BeginTransactionAsync(ct);
        try
        {
            db.SchoolId = schoolId;
            writing = write;
            db.ChangeTracker.QueryTrackingBehavior = write
                ? QueryTrackingBehavior.TrackAll
                : QueryTrackingBehavior.NoTracking;
            // Row-level security shows only the rows of this school; without the setting no row is visible.
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT set_config('vairas.school_id',{schoolId.ToString("D")},true)",
                ct
            );
            // A statement waits for a lock a few seconds at most instead of hanging.
            await db.Database.ExecuteSqlRawAsync("SET LOCAL lock_timeout = '3s'", ct);
            if (write)
            {
                // The lock of the school row serializes the commands of a school.
                await db
                    .Schools.FromSqlInterpolated($"SELECT * FROM school WHERE school_id={schoolId} FOR UPDATE")
                    .LoadAsync(ct);
            }

            return new UnitOfWorkTransaction(db, transaction);
        }
        catch
        {
            await transaction.DisposeAsync();
            db.ChangeTracker.Clear();
            db.SchoolId = Guid.Empty;
            throw;
        }
    }
}
