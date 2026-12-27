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
    /// <summary>
    /// The users to notify about a lesson or an assessment: the learners of the enrollments and, for a lesson, the
    /// teacher — those of them who are active users and members of the school now. The owner of users is asked
    /// between two reads, and the second read refuses a school that has changed in between.
    /// </summary>
    public async Task<NotificationRecipientsDto> ResolveAsync(
        ResolveNotificationRecipientsCommand request,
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
        var (school, studentIds) = await ReadLearnersAsync(request, ct);
        if (school.Status != SchoolStatus.Active)
        {
            return new(request.SchoolId, school.Name, school.Revision, [], started.AddSeconds(30));
        }

        // No SQL transaction spans the remote User Management bindings.
        var bindings = await BindingsAsync(request, studentIds, ct);
        await using var transaction = await unitOfWork.BeginTransactionAsync(request.SchoolId, false, ct);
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

        var now = await unitOfWork.NowAsync(ct);
        var memberships = await membershipRepository.ListAsync(ct);
        var users = bindings
            .Where(x =>
                x.Binding.Active
                && x.Binding.UserId != Guid.Empty
                && memberships.Any(m =>
                    m.UserId == x.Binding.UserId && m.Role == x.Role && SchoolRules.Effective(m, now)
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

    /// <summary>
    /// The school and the learners of the enrollments that have started and are active; an assessment is also told
    /// to a learner who has completed. A school that is not active has no one to notify.
    /// </summary>
    private async Task<(School School, Guid[] StudentIds)> ReadLearnersAsync(
        ResolveNotificationRecipientsCommand request,
        CancellationToken ct
    )
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(request.SchoolId, false, ct);
        var school = await schoolRepository.FindAsync(request.SchoolId, ct)
            ?? throw new NotFoundException(FailureReasons.NotFound);
        if (school.Status != SchoolStatus.Active)
        {
            return (school, []);
        }

        if ((await operationRepository.ListPendingCoordinationAsync(ct)).Count != 0)
        {
            throw new ServiceUnavailableException(FailureReasons.DependencyUnavailable);
        }

        var now = await unitOfWork.NowAsync(ct);
        var enrollments = await enrollmentRepository.ListByIdsAsync(request.EnrollmentIds, ct);
        var studentIds = enrollments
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
        return (school, studentIds);
    }

    /// <summary>The users behind the profiles, asked sixteen at a time.</summary>
    private async Task<List<(ProfileBinding Binding, SchoolRole Role)>> BindingsAsync(
        ResolveNotificationRecipientsCommand request,
        Guid[] studentIds,
        CancellationToken ct
    )
    {
        var bindings = new List<(ProfileBinding Binding, SchoolRole Role)>();
        foreach (var batch in studentIds.Chunk(16))
        {
            var students = await Task.WhenAll(batch.Select(id => activity.BindingAsync(ProfileKinds.Student, id, ct)));
            bindings.AddRange(students.Select(x => (x, SchoolRole.Student)));
        }

        if (request.Kind == "Lesson" && request.TeacherId is Guid teacherId)
        {
            bindings.Add((await activity.BindingAsync(ProfileKinds.Teacher, teacherId, ct), SchoolRole.Teacher));
        }

        return bindings;
    }
}
