namespace Vairas.SchoolManagement.Controllers.Common.Responses;

/// <summary>Current invitation metadata addressed exclusively to the caller.</summary>
public sealed record InvitationListResponse(
    IReadOnlyList<InvitationResponse> Items,
    string? NextCursor,
    DateTimeOffset ServerTime
);
