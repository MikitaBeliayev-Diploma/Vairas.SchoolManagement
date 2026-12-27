namespace Vairas.SchoolManagement.Business.Options;

public sealed class SchoolAccessOptions
{
    public Guid[] PlatformOperatorUserIds { get; set; } = [];
    public Guid[] LessonCorrectionUserIds { get; set; } = [];

    /// <summary>A platform operator acts in any school without being a member of it.</summary>
    public bool IsPlatformOperator(Guid userId)
    {
        return PlatformOperatorUserIds.Contains(userId);
    }
}
