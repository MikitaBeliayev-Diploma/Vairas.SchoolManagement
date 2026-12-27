namespace Vairas.SchoolManagement.Business.Models;

public sealed record ProfileBinding(string Kind, Guid ProfileId, Guid UserId, bool Active);
