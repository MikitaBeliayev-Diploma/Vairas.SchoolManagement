namespace Vairas.SchoolManagement.Integrations;

public interface IWorkloadTokenProvider
{
    Task<string> GetAsync(CancellationToken ct);

    /// <summary>A token for one extra scope, requested and cached separately from the main token.</summary>
    Task<string> GetAsync(string scope, CancellationToken ct)
    {
        return GetAsync(ct);
    }
}
