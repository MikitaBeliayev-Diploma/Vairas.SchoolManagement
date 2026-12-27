namespace Vairas.SchoolManagement.Business.Services;

public sealed class NotificationRecipientsService(
    IUnitOfWork unitOfWork,
    ISchoolRepository schoolRepository,
    IMembershipRepository membershipRepository,
    IEnrollmentRepository enrollmentRepository,
    IOperationRepository operationRepository,
    IUserActivity activity,
    TimeProvider clock
) : INotificationRecipientsService
{
    public async Task<NotificationRecipientsResponse> ResolveAsync(
        NotificationRecipientsRequest request,
        CancellationToken ct
    )
    {
        SchoolRules.Id(request.SchoolId);
        if (
            request.EnrollmentIds is null
            || request.EnrollmentIds.Length > 500
            || request.EnrollmentIds.Any(x => x == Guid.Empty)
            || request.Kind is not ("Lesson" or "Assessment")
            || request.TeacherId == Guid.Empty
        )
        {
            throw new BadRequestException(FailureReasons.ValidationFailed);
        }

        var started = clock.GetUtcNow();
        School school;
        Guid[] studentIds;
        await using (var transaction = await unitOfWork.BeginTransactionAsync(request.SchoolId, false, ct))
        {
            school = await schoolRepository.FindAsync(request.SchoolId, ct)
                ?? throw new NotFoundException(FailureReasons.NotFound);
            if (school.Status != SchoolStatus.Active)
            {
                return new(request.SchoolId, school.Name, school.Revision, [], started.AddSeconds(30));
            }

            if ((await operationRepository.ListPendingCoordinationAsync(ct)).Count != 0)
            {
                throw new ServiceUnavailableException(FailureReasons.DependencyUnavailable);
            }

            var now = await unitOfWork.NowAsync(ct);
            studentIds = (await enrollmentRepository.ListByIdsAsync(request.EnrollmentIds, ct))
                .Where(x =>
                    x.StartedAt <= now
                    && (
                        x.Status == EnrollmentStatus.Active && (x.EndedAt is null || x.EndedAt > now)
                        || request.Kind == "Assessment" && x.Status == EnrollmentStatus.Completed
                    )
                )
                .Select(x => x.StudentId)
                .Distinct()
                .ToArray();
        }
        // No SQL transaction spans the remote User Management bindings.
        var bindings = new List<(ProfileBinding Binding, SchoolRole Role)>();
        foreach (var batch in studentIds.Chunk(16))
        {
            bindings.AddRange(
                (await Task.WhenAll(batch.Select(id => activity.BindingAsync("Student", id, ct)))).Select(x =>
                    (x, SchoolRole.Student)
                )
            );
        }

        if (request.Kind == "Lesson" && request.TeacherId is Guid teacher)
        {
            bindings.Add((await activity.BindingAsync("Teacher", teacher, ct), SchoolRole.Teacher));
        }

        await using var verify = await unitOfWork.BeginTransactionAsync(request.SchoolId, false, ct);
        var current = await schoolRepository.FindAsync(request.SchoolId, ct)
            ?? throw new NotFoundException(FailureReasons.NotFound);
        if (
            current.Status != SchoolStatus.Active
            || current.Revision != school.Revision
            || clock.GetUtcNow() >= started.AddSeconds(30)
        )
        {
            throw new ServiceUnavailableException(FailureReasons.DependencyUnavailable);
        }

        var time = await unitOfWork.NowAsync(ct);
        var memberships = await membershipRepository.ListAsync(ct);
        var users = bindings
            .Where(x =>
                x.Binding.Active
                && x.Binding.UserId != Guid.Empty
                && memberships.Any(m =>
                    m.UserId == x.Binding.UserId && m.Role == x.Role && SchoolRules.Effective(m, time)
                )
            )
            .Select(x => x.Binding.UserId)
            .Distinct()
            .Order()
            .ToArray();
        // A person who is both the learner and the instructor of the same lesson is addressed as the learner.
        var teachers = bindings
            .Where(x =>
                x.Role == SchoolRole.Teacher
                && users.Contains(x.Binding.UserId)
                && !bindings.Any(o => o.Role == SchoolRole.Student && o.Binding.UserId == x.Binding.UserId)
            )
            .Select(x => x.Binding.UserId)
            .Distinct()
            .Order()
            .ToArray();
        return new(request.SchoolId, current.Name, current.Revision, users, started.AddSeconds(30), teachers);
    }
}
