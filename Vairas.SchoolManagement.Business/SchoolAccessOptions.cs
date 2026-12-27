namespace Vairas.SchoolManagement.Business;

public sealed class SchoolAccessOptions
{
    public Guid[] PlatformOperatorUserIds { get; set; } = [];
    public Guid[] LessonCorrectionUserIds { get; set; } = [];
}
