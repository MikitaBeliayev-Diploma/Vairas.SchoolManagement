namespace Vairas.SchoolManagement.Mappings;

/// <summary>Between the HTTP contract and the business layer.</summary>
public static class AssistantMappings
{
    public static CheckAssistantAccessCommand ToCommand(this AssistantAccessRequest request)
    {
        return new(request.SchoolId, request.ActorUserId);
    }

    public static AssistantAccessResponse ToResponse(this AssistantAccessDto dto)
    {
        return new(dto.SchoolId, dto.ActorUserId, dto.Allowed, dto.CanAudit, dto.AccessStamp, dto.ValidUntil);
    }
}
