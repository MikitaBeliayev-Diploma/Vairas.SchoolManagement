namespace Vairas.SchoolManagement.Business.Interfaces;

public interface IAssistantAccessService
{
    Task<AssistantAccessDto> ReadAsync(CheckAssistantAccessCommand request, CancellationToken ct);
}
