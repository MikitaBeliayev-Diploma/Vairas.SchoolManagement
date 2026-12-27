namespace Vairas.SchoolManagement.Business.Dtos;

/// <summary>Immutable roster revision, filtered for the entire interval.</summary>
public sealed record ParticipantsDto(
    Guid GroupId,
    Guid SchoolId,
    long MembershipVersion,
    IReadOnlyList<ParticipantDto> Participants
);
