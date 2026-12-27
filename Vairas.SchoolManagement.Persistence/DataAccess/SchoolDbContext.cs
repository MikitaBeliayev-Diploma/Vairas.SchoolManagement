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

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(SchoolDbContext).Assembly);
        // Every column is named after its property in snake_case, so no configuration names columns itself.
        var names = new NpgsqlSnakeCaseNameTranslator();
        foreach (var entity in modelBuilder.Model.GetEntityTypes())
        {
            foreach (var property in entity.GetProperties())
            {
                property.SetColumnName(names.TranslateMemberName(property.Name));
            }
        }
    }
}
