namespace Vairas.SchoolManagement.Business.Services;

public sealed class SchoolProvisioningService(
    IUnitOfWork unitOfWork,
    ISchoolRepository schoolRepository,
    IMembershipRepository membershipRepository,
    IInvitationRepository invitationRepository,
    ISchoolAdmission admission,
    SchoolAccessOptions access
) : ISchoolProvisioningService
{
    public async Task<SchoolAuthorityResponse> ProvisioningAsync(SchoolAuthorityRequest r, CancellationToken ct)
    {
        SchoolRules.Id(r.SchoolId);
        SchoolRules.Id(r.ActorUserId);
        SchoolRules.Id(r.TargetUserId);
        if (r.Role is not (SchoolRole.Teacher or SchoolRole.Administrator))
        {
            throw new BadRequestException(FailureReasons.ValidationFailed);
        }

        if (r.InvitationId.HasValue)
        {
            SchoolRules.Id(r.InvitationId.Value);
        }

        await using var transaction = await unitOfWork.BeginTransactionAsync(r.SchoolId, false, ct);
        var now = await unitOfWork.NowAsync(ct);
        var active = await schoolRepository.FindActiveAsync(r.SchoolId, ct) is not null;
        var allowed = false;
        Guid? issuerUserId = null;
        var basis = "denied";
        var until = now.AddSeconds(15);
        if (
            active
            && r.Bootstrap
            && r.Role == SchoolRole.Administrator
            && r.InvitationId is null
            && access.IsPlatformOperator(r.ActorUserId)
        )
        {
            allowed = !(await membershipRepository.ListInRoleAsync(SchoolRole.Administrator, ct)).Any(x =>
                SchoolRules.Effective(x, now)
            );
            if (allowed)
            {
                basis = "configured-operator:first-administrator";
                issuerUserId = r.ActorUserId;
            }
        }
        else if (active && !r.Bootstrap && r.ActorUserId == r.TargetUserId && r.InvitationId is Guid invitationId)
        {
            var i = await invitationRepository.FindOfTargetInRoleAsync(invitationId, r.TargetUserId, r.Role, ct);
            if (
                i is not null
                && (i.Status == InvitationStatus.Accepted || i.Status == InvitationStatus.Pending && i.ExpiresAt > now)
                && await admission.FindValidIssuerAsync(i, now, ct) is Guid issuer
            )
            {
                allowed = true;
                issuerUserId = issuer;
                basis = $"invitation:{i.InvitationId:D}:revision:{i.Revision}";
                if (i.Status == InvitationStatus.Pending && i.ExpiresAt < until)
                {
                    until = i.ExpiresAt;
                }
            }
        }
        return new(
            allowed,
            r.ActorUserId,
            r.TargetUserId,
            r.SchoolId,
            r.InvitationId,
            r.Role,
            r.Bootstrap,
            basis,
            until,
            issuerUserId
        );
    }
}
