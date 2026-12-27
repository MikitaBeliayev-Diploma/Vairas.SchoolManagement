namespace Vairas.SchoolManagement.Persistence.DataAccess;

public sealed class SchoolDbContext(DbContextOptions<SchoolDbContext> options) : DbContext(options)
{
    /// <summary>The school of the open transaction; empty outside one. The unit of work sets it.</summary>
    public Guid SchoolId { get; set; }

    public DbSet<School> Schools => Set<School>();
    public DbSet<Branch> Branches => Set<Branch>();
    public DbSet<SchoolMembership> SchoolMemberships => Set<SchoolMembership>();
    public DbSet<MembershipPermissionGrant> MembershipPermissionGrants => Set<MembershipPermissionGrant>();
    public DbSet<MembershipReview> MembershipReviews => Set<MembershipReview>();
    public DbSet<StudentEnrollment> StudentEnrollments => Set<StudentEnrollment>();
    public DbSet<EnrollmentStatusHistory> EnrollmentStatusHistory => Set<EnrollmentStatusHistory>();
    public DbSet<TrainingGroup> TrainingGroups => Set<TrainingGroup>();
    public DbSet<StudentGroupMembership> StudentGroupMemberships => Set<StudentGroupMembership>();
    public DbSet<TeacherGroupAssignment> TeacherGroupAssignments => Set<TeacherGroupAssignment>();
    public DbSet<GroupRosterRevision> GroupRosterRevisions => Set<GroupRosterRevision>();
    public DbSet<GroupRosterMember> GroupRosterMembers => Set<GroupRosterMember>();
    public DbSet<SchoolInvitation> SchoolInvitations => Set<SchoolInvitation>();
    public DbSet<SchoolOperation> SchoolOperations => Set<SchoolOperation>();
    public DbSet<SchoolCoordination> SchoolCoordinations => Set<SchoolCoordination>();
    public DbSet<SchoolLearningOutbox> LearningOutbox => Set<SchoolLearningOutbox>();
    public DbSet<SchoolIntegrationInbox> IntegrationInbox => Set<SchoolIntegrationInbox>();

    /// <summary>
    /// The rows of the school of the open transaction. The repositories read through this, so a query is limited to
    /// the school by the service as well as by the row-level security of the database.
    /// </summary>
    public IQueryable<TEntity> OfSchool<TEntity>()
        where TEntity : class, ISchoolRow
    {
        return Set<TEntity>().Where(x => x.SchoolId == SchoolId);
    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        SchoolModel.Configure(builder);
        builder
            .Entity<SchoolCoordination>()
            .ToTable("school_coordination")
            .HasKey(x => new { x.OperationId, x.SchoolId });
        var names = new Npgsql.NameTranslation.NpgsqlSnakeCaseNameTranslator();
        foreach (var property in builder.Entity<SchoolCoordination>().Metadata.GetProperties())
        {
            property.SetColumnName(names.TranslateMemberName(property.Name));
        }

        builder.Entity<SchoolLearningOutbox>().ToTable("school_learning_outbox").HasKey(x => x.Id);
        foreach (var property in builder.Entity<SchoolLearningOutbox>().Metadata.GetProperties())
        {
            property.SetColumnName(names.TranslateMemberName(property.Name));
        }

        builder.Entity<SchoolLearningOutbox>().HasIndex(x => new { x.SentAt, x.NextAttemptAt });
        builder.Entity<MembershipReview>(e =>
        {
            e.ToTable("membership_review").HasKey(x => x.ReviewId);
            e.HasIndex(x => new
                {
                    x.SourceEventId,
                    x.TargetKind,
                    x.TargetId,
                })
                .IsUnique();
            e.HasIndex(x => new { x.SchoolId, x.ResolvedAt });
            e.Property(x => x.TargetKind).HasMaxLength(32);
            e.Property(x => x.ReasonCode).HasMaxLength(64);
            e.Property(x => x.SubjectRole).HasMaxLength(16);
            e.Property(x => x.ResolutionNote).HasMaxLength(500);
        });
        builder.Entity<SchoolIntegrationInbox>(e =>
        {
            e.ToTable("integration_inbox").HasKey(x => x.EventId);
            e.Property(x => x.Producer).HasMaxLength(32);
            e.Property(x => x.EventType).HasMaxLength(64);
            e.Property(x => x.Fingerprint).HasMaxLength(64);
            e.Property(x => x.Outcome).HasMaxLength(32);
        });
        foreach (var type in new[] { typeof(MembershipReview), typeof(SchoolIntegrationInbox) })
        {
            foreach (var property in builder.Entity(type).Metadata.GetProperties())
            {
                property.SetColumnName(names.TranslateMemberName(property.Name));
            }
        }
    }
}
