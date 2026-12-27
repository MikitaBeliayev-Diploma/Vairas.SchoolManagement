namespace Vairas.SchoolManagement.Persistence.EntityTypeConfigurations;

public sealed class SchoolLearningOutboxConfiguration : IEntityTypeConfiguration<SchoolLearningOutbox>
{
    public void Configure(EntityTypeBuilder<SchoolLearningOutbox> builder)
    {
        builder.ToTable("school_learning_outbox").HasKey(x => x.Id);
        builder.HasIndex(x => new { x.SentAt, x.NextAttemptAt });
    }
}
