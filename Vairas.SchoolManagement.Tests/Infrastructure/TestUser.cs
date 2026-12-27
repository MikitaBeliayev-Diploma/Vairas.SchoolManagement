extern alias Authentication;
extern alias UserManagement;

namespace Vairas.SchoolManagement.Tests.Infrastructure;

public sealed record TestUser(Guid UserId, TokenPair Tokens);
