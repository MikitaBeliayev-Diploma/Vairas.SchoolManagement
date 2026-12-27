namespace Vairas.SchoolManagement.Controllers.Notifications;

[Route("internal/v1/notifications/recipients"), Authorize(Policy = AuthorizationPolicies.NotificationsRead)]
public sealed class NotificationRecipientsController(INotificationRecipientsService service) : VairasApiBaseController
{
    /// <summary>Resolve current permitted recipients for a trusted lesson or assessment source.</summary>
    [HttpPost(Name = "resolveNotificationRecipients")]
    public async Task<NotificationRecipientsResponse> Resolve(
        NotificationRecipientsRequest request,
        CancellationToken ct
    )
    {
        return (await service.ResolveAsync(request.ToCommand(), ct)).ToResponse();
    }
}
