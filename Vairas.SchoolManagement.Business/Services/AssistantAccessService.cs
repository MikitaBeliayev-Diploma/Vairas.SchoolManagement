namespace Vairas.SchoolManagement.Business.Services;

public sealed class AssistantAccessService(
    IUnitOfWork unitOfWork,
    ISchoolRepository schoolRepository,
    IMembershipRepository membershipRepository,
    TimeProvider clock
) : IAssistantAccessService
{
    public async Task<AssistantAccessResponse> ReadAsync(AssistantAccessRequest request, CancellationToken ct)
    {
        SchoolRules.Id(request.SchoolId);
        SchoolRules.Id(request.ActorUserId);
        await using var transaction = await unitOfWork.BeginTransactionAsync(request.SchoolId, false, ct);
        var now = await unitOfWork.NowAsync(ct);
        var school = await schoolRepository.FindAsync(request.SchoolId, ct);
        var memberships = (await membershipRepository.ListOfUserAsync(request.ActorUserId, ct))
            .Where(m => SchoolRules.Effective(m, now))
            .OrderBy(m => m.MembershipId)
            .ToArray();
        var membershipIds = memberships.Select(m => m.MembershipId).ToArray();
        var grants = (await membershipRepository.ListGrantsAsync(membershipIds, ct))
            .Where(g => g.StartedAt <= now && (g.EndedAt is null || g.EndedAt > now))
            .OrderBy(g => g.GrantId)
            .ToArray();
        var allowed = school?.Status == SchoolStatus.Active && memberships.Length > 0;
        var stamp = Convert.ToHexStringLower(
            SHA256.HashData(
                JsonSerializer.SerializeToUtf8Bytes(
                    new
                    {
                        version = 1,
                        school = request.SchoolId,
                        actor = request.ActorUserId,
                        school?.Status,
                        memberships = memberships.Select(m => new
                        {
                            m.MembershipId,
                            m.Role,
                            m.Revision,
                            m.StartedAt,
                        }),
                        grants = grants.Select(g => new
                        {
                            g.GrantId,
                            g.MembershipId,
                            g.Permission,
                            g.StartedAt,
                        }),
                    }
                )
            )
        );
        return new(
            request.SchoolId,
            request.ActorUserId,
            allowed,
            allowed && memberships.Any(m => m.Role == SchoolRole.Administrator),
            stamp,
            clock.GetUtcNow().AddSeconds(30)
        );
    }
}
