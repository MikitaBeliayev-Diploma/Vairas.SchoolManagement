namespace Vairas.SchoolManagement.Business.Events;

/// <summary>A group got its teacher. The property names and their order are the contract with the readers.</summary>
public sealed record TeacherAssignedToGroupEvent(
    Guid SchoolId,
    Guid GroupId,
    Guid TeacherId,
    DateTimeOffset AssignedAt
);
