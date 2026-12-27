namespace Vairas.SchoolManagement.Security.Actors;

public interface ISchoolActorFactory
{
    Task<SchoolActor> CreateAsync(HttpContext http, CancellationToken ct);
}
