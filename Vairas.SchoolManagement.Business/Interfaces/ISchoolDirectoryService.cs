namespace Vairas.SchoolManagement.Business.Interfaces;

/// <summary>The people of a school: its memberships, their names and its teachers.</summary>
public interface ISchoolDirectoryService
{
    Task<IReadOnlyList<TeacherResourceResponse>> TeachersAsync(Guid school, SchoolActor actor, CancellationToken ct);

    Task<IReadOnlyList<MembershipResponse>> MembershipsAsync(Guid school, SchoolActor actor, CancellationToken ct);

    Task<IReadOnlyList<SchoolPersonResponse>> PeopleAsync(Guid school, SchoolActor actor, CancellationToken ct);
}
