namespace Vairas.SchoolManagement.Business.Dtos;

public sealed record MembershipReviewDto(
    Guid ReviewId,
    Guid SchoolId,
    string TargetKind,
    Guid TargetId,
    string ReasonCode,
    string SubjectRole,
    Guid SubjectUserId,
    Guid SourceEventId,
    DateTimeOffset RaisedAt,
    DateTimeOffset? ResolvedAt,
    Guid? ResolvedByUserId,
    string? ResolutionNote
);
