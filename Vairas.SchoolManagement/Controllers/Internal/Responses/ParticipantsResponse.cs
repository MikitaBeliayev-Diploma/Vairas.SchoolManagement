namespace Vairas.SchoolManagement.Controllers.Internal.Responses;

/// <summary>Immutable roster revision, filtered for the entire interval.</summary>
public sealed record ParticipantsResponse(
    Guid GroupId,
    Guid SchoolId,
    long MembershipVersion,
    IReadOnlyList<ParticipantResponse> Participants
);
