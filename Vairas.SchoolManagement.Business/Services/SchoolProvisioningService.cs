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
    public async Task<SchoolAuthorityDto> ProvisioningAsync(CheckSchoolAuthorityCommand request, CancellationToken ct)
    {
        SchoolRules.Id(request.SchoolId);
        SchoolRules.Id(request.ActorUserId);
        SchoolRules.Id(request.TargetUserId);
        if (request.Role is not (SchoolRole.Teacher or SchoolRole.Administrator))
        {
            throw new BadRequestException(FailureReasons.ValidationFailed);
        }

        if (request.InvitationId.HasValue)
        {
            SchoolRules.Id(request.InvitationId.Value);
        }

        await using var transaction = await unitOfWork.BeginTransactionAsync(request.SchoolId, false, ct);
        var now = await unitOfWork.NowAsync(ct);
        var active = await schoolRepository.FindActiveAsync(request.SchoolId, ct) is not null;
        var allowed = false;
        Guid? issuerUserId = null;
        var basis = "denied";
        var until = now.AddSeconds(15);
        if (
            active
            && request.Bootstrap
            && request.Role == SchoolRole.Administrator
            && request.InvitationId is null
            && access.IsPlatformOperator(request.ActorUserId)
        )
        {
            allowed = !(await membershipRepository.ListInRoleAsync(SchoolRole.Administrator, ct)).Any(x =>
                SchoolRules.Effective(x, now)
            );
            if (allowed)
            {
                basis = "configured-operator:first-administrator";
                issuerUserId = request.ActorUserId;
            }
        }
        else if (
            active
            && !request.Bootstrap
            && request.ActorUserId == request.TargetUserId
            && request.InvitationId is Guid invitationId
        )
        {
            var i = await invitationRepository.FindOfTargetInRoleAsync(
                invitationId,
                request.TargetUserId,
                request.Role,
                ct
            );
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
            request.ActorUserId,
            request.TargetUserId,
            request.SchoolId,
            request.InvitationId,
            request.Role,
            request.Bootstrap,
            basis,
            until,
            issuerUserId
        );
    }
}
