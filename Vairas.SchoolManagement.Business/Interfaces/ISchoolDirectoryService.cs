namespace Vairas.SchoolManagement.Business.Interfaces;

/// <summary>The people of a school: its memberships, their names and its teachers.</summary>
public interface ISchoolDirectoryService
{
    Task<IReadOnlyList<TeacherResourceDto>> TeachersAsync(Guid school, SchoolActor actor, CancellationToken ct);

    Task<IReadOnlyList<MembershipDto>> MembershipsAsync(Guid school, SchoolActor actor, CancellationToken ct);

    Task<IReadOnlyList<SchoolPersonDto>> PeopleAsync(Guid school, SchoolActor actor, CancellationToken ct);
}
