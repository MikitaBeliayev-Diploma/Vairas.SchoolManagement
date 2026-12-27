namespace Vairas.SchoolManagement.Business.Interfaces;

public interface INotificationRecipientsService
{
    Task<NotificationRecipientsDto> ResolveAsync(ResolveNotificationRecipientsCommand request, CancellationToken ct);
}
