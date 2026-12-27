namespace Vairas.SchoolManagement.Business.Services;

public sealed class SchoolAdmission(
    IUnitOfWork unitOfWork,
    ISchoolRepository schoolRepository,
    IMembershipRepository membershipRepository,
    IEnrollmentRepository enrollmentRepository,
    ITrainingGroupRepository trainingGroupRepository,
    IOperationRepository operationRepository,
    SchoolAccessOptions access,
    TimeProvider clock
) : ISchoolAdmission
{
    public async Task<IUnitOfWorkTransaction> OpenForInvitationAsync(
        Guid school,
        SchoolActor actor,
        bool write,
        CancellationToken ct
    )
    {
        SchoolRules.Id(school);
        CommandRules.Fresh(actor, clock.GetUtcNow());
        var transaction = await unitOfWork.BeginTransactionAsync(school, write, ct);
        try
        {
            CommandRules.Fresh(actor, await unitOfWork.NowAsync(ct));
            if (write && await HasPendingCoordinationAsync(ct))
            {
                throw new ServiceUnavailableException(FailureReasons.DependencyUnavailable);
            }
            // Invitation access is authorized against the exact target or issuer below.
            // A self-only list must not reveal whether its school filter exists.
            return transaction;
        }
        catch
        {
            await transaction.DisposeAsync();
            throw;
        }
    }

    public async Task<Guid?> FindValidIssuerAsync(SchoolInvitation invitation, DateTimeOffset now, CancellationToken ct)
    {
        var operation = await operationRepository.FindAsync(invitation.IssuedOperationId, ct);
        if (operation is null || operation.ActorUserId == Guid.Empty)
        {
            return null;
        }

        if (invitation.IssuerMembershipId is Guid membership)
        {
            var m = await membershipRepository.FindAsync(membership, ct);
            return
                invitation.Role != SchoolRole.Administrator
                && m is not null
                && m.UserId == operation.ActorUserId
                && m.Role == SchoolRole.Administrator
                && SchoolRules.Effective(m, now)
                ? operation.ActorUserId
                : null;
        }
        return access.IsPlatformOperator(operation.ActorUserId) ? operation.ActorUserId : null;
    }

    public async Task<IUnitOfWorkTransaction> OpenAsync(
        Guid school,
        SchoolActor actor,
        bool administrator,
        bool write,
        CancellationToken ct
    )
    {
        SchoolRules.Id(school);
        CommandRules.Fresh(actor, clock.GetUtcNow());
        var transaction = await unitOfWork.BeginTransactionAsync(school, write, ct);
        try
        {
            var now = await unitOfWork.NowAsync(ct);
            CommandRules.Fresh(actor, now);
            var memberships = await membershipRepository.ListOfUserAsync(actor.UserId, ct);
            if (
                !access.IsPlatformOperator(actor.UserId)
                && !memberships.Any(m =>
                    SchoolRules.Effective(m, now) && (!administrator || m.Role == SchoolRole.Administrator)
                )
            )
            {
                throw new NotFoundException(FailureReasons.NotFound);
            }

            if (write && await HasPendingCoordinationAsync(ct))
            {
                throw new ServiceUnavailableException(FailureReasons.DependencyUnavailable);
            }

            var row = await schoolRepository.FindAsync(school, ct)
                ?? throw new NotFoundException(FailureReasons.NotFound);
            if (row.Status != SchoolStatus.Active)
            {
                throw new ForbiddenException(FailureReasons.AccessDenied);
            }

            return transaction;
        }
        catch
        {
            await transaction.DisposeAsync();
            throw;
        }
    }

    public async Task<bool> HasPendingCoordinationAsync(CancellationToken ct)
    {
        return (await operationRepository.ListPendingCoordinationAsync(ct)).Count > 0;
    }

    public async Task<SchoolMembership?> FindAdministratorAsync(Guid user, DateTimeOffset now, CancellationToken ct)
    {
        return (await membershipRepository.ListOfUserInRoleAsync(user, SchoolRole.Administrator, ct)).SingleOrDefault(
            x => SchoolRules.Effective(x, now)
        );
    }

    public async Task<bool> CanSeeGroupAsync(Guid group, SchoolActor actor, CancellationToken ct)
    {
        var now = await unitOfWork.NowAsync(ct);
        if (access.IsPlatformOperator(actor.UserId) || await FindAdministratorAsync(actor.UserId, now, ct) is not null)
        {
            return true;
        }

        var roles = await membershipRepository.ListOfUserAsync(actor.UserId, ct);
        if (
            actor.TeacherId is Guid teacher
            && roles.Any(m => m.Role == SchoolRole.Teacher && SchoolRules.Effective(m, now))
            && (await trainingGroupRepository.ListAssignmentsOfTeacherInGroupAsync(group, teacher, ct)).Any(x =>
                x.AssignedAt <= now && (x.EndedAt == null || x.EndedAt > now)
            )
        )
        {
            return true;
        }

        if (
            actor.StudentId is not Guid student
            || !roles.Any(m => m.Role == SchoolRole.Student && SchoolRules.Effective(m, now))
        )
        {
            return false;
        }

        var enrollments = await enrollmentRepository.ListOfStudentAsync(student, ct);
        var ids = enrollments.Select(x => x.EnrollmentId).ToArray();
        return (await trainingGroupRepository.ListAssociationsOfGroupAndEnrollmentsAsync(group, ids, ct)).Any(x =>
            x.JoinedAt <= now && (x.LeftAt == null || x.LeftAt > now)
        );
    }
}
