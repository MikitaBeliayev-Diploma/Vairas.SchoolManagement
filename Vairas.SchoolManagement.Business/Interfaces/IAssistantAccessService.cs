namespace Vairas.SchoolManagement.Business.Interfaces;

public interface IAssistantAccessService
{
    Task<AssistantAccessResponse> ReadAsync(AssistantAccessRequest request, CancellationToken ct);
}
