namespace Vairas.SchoolManagement.Persistence.EntityTypeConfigurations;

public sealed class MembershipReviewConfiguration : IEntityTypeConfiguration<MembershipReview>
{
    public void Configure(EntityTypeBuilder<MembershipReview> builder)
    {
        builder.ToTable("membership_review").HasKey(x => x.ReviewId);
        builder
            .HasIndex(x => new
            {
                x.SourceEventId,
                x.TargetKind,
                x.TargetId,
            })
            .IsUnique();
        builder.HasIndex(x => new { x.SchoolId, x.ResolvedAt });
        builder.Property(x => x.TargetKind).HasMaxLength(32);
        builder.Property(x => x.ReasonCode).HasMaxLength(64);
        builder.Property(x => x.SubjectRole).HasMaxLength(16);
        builder.Property(x => x.ResolutionNote).HasMaxLength(500);
    }
}
