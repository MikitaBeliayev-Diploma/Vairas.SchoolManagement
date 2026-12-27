namespace Vairas.SchoolManagement.Business.Dtos;

/// <summary>Current invitation metadata addressed exclusively to the caller.</summary>
public sealed record InvitationListDto(
    IReadOnlyList<InvitationDto> Items,
    string? NextCursor,
    DateTimeOffset ServerTime
);
