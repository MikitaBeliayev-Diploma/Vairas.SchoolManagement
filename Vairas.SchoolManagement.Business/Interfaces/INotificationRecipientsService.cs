namespace Vairas.SchoolManagement.Business.Interfaces;

public interface INotificationRecipientsService
{
    Task<NotificationRecipientsResponse> ResolveAsync(NotificationRecipientsRequest request, CancellationToken ct);
}
