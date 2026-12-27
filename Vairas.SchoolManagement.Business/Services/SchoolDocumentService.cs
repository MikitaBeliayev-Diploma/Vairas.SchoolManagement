namespace Vairas.SchoolManagement.Business.Services;

public sealed class SchoolDocumentService(
    IUnitOfWork unitOfWork,
    ISchoolRepository schoolRepository,
    IMembershipRepository membershipRepository,
    IEnrollmentRepository enrollmentRepository,
    ITrainingGroupRepository trainingGroupRepository,
    IUserActivity activity,
    TimeProvider clock
) : ISchoolDocumentService
{
    public async Task<DocumentAuthorityDto> AuthorityAsync(CheckDocumentAuthorityCommand request, CancellationToken ct)
    {
        SchoolRules.Id(request.SchoolId);
        SchoolRules.Id(request.ActorUserId);
        var began = clock.GetUtcNow();
        await activity.RequireActiveAsync(request.ActorUserId, ct);
        await using var transaction = await unitOfWork.BeginTransactionAsync(request.SchoolId, false, ct);
        var now = await unitOfWork.NowAsync(ct);
        var school = await schoolRepository.FindActiveAsync(request.SchoolId, ct)
            ?? throw new NotFoundException(FailureReasons.NotFound);
        var roles = (await membershipRepository.ListOfUserAsync(request.ActorUserId, ct))
            .Where(x => SchoolRules.Effective(x, now))
            .ToArray();
        var admin = roles.Any(x => x.Role == SchoolRole.Administrator);
        var self = false;
        var assigned = false;
        StudentEnrollment? enrollment = null;
        if (request.EnrollmentId is Guid id)
        {
            enrollment = await enrollmentRepository.FindAsync(id, ct)
                ?? throw new NotFoundException(FailureReasons.NotFound);
            if (!admin && roles.Any(x => x.Role == SchoolRole.Student))
            {
                var binding = await activity.BindingAsync(ProfileKinds.Student, enrollment.StudentId, ct);
                self = binding.Active && binding.UserId == request.ActorUserId;
            }
            if (!admin && roles.Any(x => x.Role == SchoolRole.Teacher) && request.TeacherId is Guid teacher)
            {
                var binding = await activity.BindingAsync(ProfileKinds.Teacher, teacher, ct);
                if (binding.Active && binding.UserId == request.ActorUserId)
                {
                    var groups = (await trainingGroupRepository.ListAssociationsOfEnrollmentAsync(id, ct))
                        .Where(x => x.JoinedAt <= now && (x.LeftAt is null || x.LeftAt > now))
                        .Select(x => x.GroupId)
                        .ToArray();
                    assigned = (
                        await trainingGroupRepository.ListAssignmentsOfTeacherInGroupsAsync(teacher, groups, ct)
                    ).Any(x => x.AssignedAt <= now && (x.EndedAt is null || x.EndedAt > now));
                }
            }
        }
        // A scope-only request authorizes no enrollment or file; DM must make the exact enrollment check after resolving its local resource.
        if (!admin && !self && !assigned && !(request.EnrollmentId is null && roles.Length > 0))
        {
            throw new NotFoundException(FailureReasons.NotFound);
        }

        if (clock.GetUtcNow() >= began.AddSeconds(30))
        {
            throw new ServiceUnavailableException(FailureReasons.DependencyUnavailable);
        }

        return new(
            request.SchoolId,
            request.ActorUserId,
            request.EnrollmentId,
            enrollment?.StudentId,
            school.Name,
            enrollment?.CategoryCode ?? "",
            enrollment?.Status.ToString() ?? "",
            school.Revision,
            enrollment?.Revision ?? 0,
            admin,
            self,
            assigned,
            began.AddSeconds(30)
        );
    }
}
