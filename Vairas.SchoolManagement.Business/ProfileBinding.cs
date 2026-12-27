namespace Vairas.SchoolManagement.Business;

public sealed record ProfileBinding(string Kind, Guid ProfileId, Guid UserId, bool Active);
