namespace Vairas.SchoolManagement.Business.Services;

public sealed class SchedulingTransitionBuilder(
    IUnitOfWork unitOfWork,
    IMembershipRepository membershipRepository,
    IEnrollmentRepository enrollmentRepository,
    ITrainingGroupRepository trainingGroupRepository,
    IUserActivity activity,
    SchoolAccessOptions access,
    ISchoolSchedulingClient scheduling,
    TimeProvider clock
) : ISchedulingTransitionBuilder
{
    /// <summary>
    /// Describes the change the way Scheduling sees it: what is affected, whether it takes something away from the
    /// plan, and for a change of a group the roster each of its planned lessons would have.
    /// </summary>
    public async Task<SchedulingTransition> BuildAsync(
        SchoolCoordination coordination,
        SchoolChangeCommand request,
        CancellationToken ct
    )
    {
        var kind = request.Kind switch
        {
            SchoolChangeKinds.AssignGroup or SchoolChangeKinds.RemoveGroup => "Group",
            SchoolChangeKinds.SchoolStatus => "School",
            SchoolChangeKinds.BranchStatus => "Branch",
            SchoolChangeKinds.EndEnrollment => "Enrollment",
            SchoolChangeKinds.EndMembership => "Membership",
            SchoolChangeKinds.AssignTeacher => "Group",
            _ => "Membership",
        };
        var target = request.GroupId ?? request.TargetId;
        var reduces =
            request.Kind
                is SchoolChangeKinds.EndEnrollment
                    or SchoolChangeKinds.EndMembership
                    or SchoolChangeKinds.AssignTeacher
            || request.Kind is SchoolChangeKinds.SchoolStatus or SchoolChangeKinds.BranchStatus
                && request.Status == "Inactive";
        SchedulingRosterChange[] rosters = request.Kind
            is SchoolChangeKinds.AssignGroup
                or SchoolChangeKinds.RemoveGroup
            ? await RostersOfPlannedLessonsAsync(coordination, request, target, ct)
            : [];
        string? resourceKind = null;
        Guid? resourceId = null;
        if (request.Kind == SchoolChangeKinds.EndEnrollment)
        {
            resourceKind = "Student";
            resourceId = await StudentOfEnrollmentAsync(coordination.SchoolId, request.TargetId, ct);
        }
        else if (request.Kind == SchoolChangeKinds.EndMembership && request.TeacherId is Guid teacherId)
        {
            resourceKind = "Instructor";
            resourceId = teacherId;
        }
        else if (request.Kind == SchoolChangeKinds.EndMembership && request.StudentId is Guid studentId)
        {
            resourceKind = "Student";
            resourceId = studentId;
        }
        else if (
            request.Kind == SchoolChangeKinds.EndMembership
            && await RoleOfMembershipAsync(coordination.SchoolId, request.TargetId, ct) != SchoolRole.Administrator
        )
        {
            // The teacher or the learner behind the membership is not known, so the whole school is fenced.
            kind = "School";
            target = coordination.SchoolId;
        }

        return new(
            coordination.SchoolId,
            coordination.OperationId,
            coordination.ActorUserId,
            coordination.BeforeRevision,
            coordination.AfterRevision,
            kind,
            target,
            coordination.EffectiveFrom,
            reduces,
            resourceKind,
            resourceId,
            rosters
        );
    }

    /// <summary>
    /// For the member of staff or the learner whose membership ends, finds the teacher or student profile Scheduling
    /// plans with: the one among the school's teachers or learners that is bound to the same user.
    /// </summary>
    public async Task<SchoolChangeCommand> ResolveMembershipResourceAsync(
        Guid school,
        SchoolChangeCommand request,
        SchoolActor actor,
        CancellationToken ct
    )
    {
        var (member, candidates) = await ReadMemberAndProfilesAsync(school, request, actor, ct);
        if (member.Role == SchoolRole.Teacher)
        {
            var planned = await scheduling.ImpactsAsync(school, "School", school, clock.GetUtcNow(), ct);
            candidates = candidates.Concat(planned.Select(x => x.TeacherId)).Distinct().ToArray();
        }

        foreach (var id in candidates)
        {
            var binding = await activity.BindingAsync(
                member.Role == SchoolRole.Teacher ? "Teacher" : "Student",
                id,
                ct
            );
            if (binding.UserId == member.UserId)
            {
                return request with
                {
                    UserId = member.UserId,
                    TeacherId = member.Role == SchoolRole.Teacher ? id : null,
                    StudentId = member.Role == SchoolRole.Student ? id : null,
                };
            }
        }

        // Without a retained owner binding, use the conservative whole-school future-allocation fence.
        return request with
        {
            UserId = member.UserId,
        };
    }

    /// <summary>
    /// Each planned lesson of the group gets the learners who are in the group and enrolled for the whole of that
    /// lesson, without the enrollment that is being moved; when it joins it is added to every lesson.
    /// </summary>
    private async Task<SchedulingRosterChange[]> RostersOfPlannedLessonsAsync(
        SchoolCoordination coordination,
        SchoolChangeCommand request,
        Guid groupId,
        CancellationToken ct
    )
    {
        var lessons = await scheduling.ImpactsAsync(
            coordination.SchoolId,
            "Group",
            groupId,
            coordination.EffectiveFrom,
            ct
        );
        await using var transaction = await unitOfWork.BeginTransactionAsync(coordination.SchoolId, false, ct);
        var group = (await trainingGroupRepository.FindAsync(groupId, ct))!;
        var members = await trainingGroupRepository.ListAssociationsOfGroupAsync(groupId, ct);
        var enrollments = await enrollmentRepository.ListAsync(ct);
        var rosters = new List<SchedulingRosterChange>();
        foreach (var lesson in lessons)
        {
            var participants = members
                .Where(x =>
                    x.EnrollmentId != request.TargetId
                    && SchoolRules.Covers(x.JoinedAt, x.LeftAt, lesson.StartsAt, lesson.EndsAt)
                )
                .Select(x => enrollments.Single(e => e.EnrollmentId == x.EnrollmentId))
                .Where(e => SchoolRules.Covers(e.StartedAt, e.EndedAt, lesson.StartsAt, lesson.EndsAt))
                .Select(e => new SchedulingParticipantDto(e.EnrollmentId, e.StudentId))
                .ToList();
            if (request.Kind == SchoolChangeKinds.AssignGroup)
            {
                var added = enrollments.Single(e => e.EnrollmentId == request.TargetId);
                participants.Add(new(added.EnrollmentId, added.StudentId));
            }

            rosters.Add(
                new(
                    lesson.LessonId,
                    lesson.Version,
                    group.MembershipRevision + 1,
                    participants.OrderBy(x => x.StudentId).ToArray()
                )
            );
        }

        return rosters.ToArray();
    }

    private async Task<Guid> StudentOfEnrollmentAsync(Guid school, Guid enrollmentId, CancellationToken ct)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(school, false, ct);
        return (await enrollmentRepository.FindAsync(enrollmentId, ct))!.StudentId;
    }

    private async Task<SchoolRole> RoleOfMembershipAsync(Guid school, Guid membershipId, CancellationToken ct)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(school, false, ct);
        return (await membershipRepository.FindAsync(membershipId, ct))!.Role;
    }

    /// <summary>
    /// The membership and the profiles it may belong to: the learners of the school's enrollments or the teachers of
    /// its groups. Only an administrator or the platform operator gets this far.
    /// </summary>
    private async Task<(SchoolMembership Member, Guid[] Candidates)> ReadMemberAndProfilesAsync(
        Guid school,
        SchoolChangeCommand request,
        SchoolActor actor,
        CancellationToken ct
    )
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(school, false, ct);
        var roles = await membershipRepository.ListOfUserAsync(actor.UserId, ct);
        if (
            !access.IsPlatformOperator(actor.UserId)
            && !roles.Any(x => x.Role == SchoolRole.Administrator && SchoolRules.Effective(x, clock.GetUtcNow()))
        )
        {
            throw new NotFoundException(FailureReasons.NotFound);
        }

        var member = await membershipRepository.FindAsync(request.TargetId, ct)
            ?? throw new NotFoundException(FailureReasons.NotFound);
        Guid[] candidates = [];
        if (member.Role == SchoolRole.Student)
        {
            candidates = (await enrollmentRepository.ListAsync(ct)).Select(x => x.StudentId).Distinct().ToArray();
        }
        else if (member.Role == SchoolRole.Teacher)
        {
            var assignments = await trainingGroupRepository.ListTeacherAssignmentsAsync(ct);
            candidates = assignments.Select(x => x.TeacherId).Distinct().ToArray();
        }

        return (member, candidates);
    }
}
