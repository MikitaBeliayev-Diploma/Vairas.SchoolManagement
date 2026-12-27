namespace Vairas.SchoolManagement.Integrations;

public interface ISchoolActorFactory
{
    Task<SchoolActor> CreateAsync(HttpContext http, CancellationToken ct);
}
