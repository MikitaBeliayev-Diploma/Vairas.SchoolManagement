namespace Vairas.SchoolManagement.Business;

public interface IAssistantAccessService
{
    Task<AssistantAccessResponse> ReadAsync(AssistantAccessRequest request, CancellationToken ct);
}
