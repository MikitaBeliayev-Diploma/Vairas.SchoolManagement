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
    public async Task<SchedulingTransition> BuildAsync(
        SchoolCoordination row,
        SchoolChangeRequest r,
        CancellationToken ct
    )
    {
        var kind = r.Kind switch
        {
            "AssignGroup" or "RemoveGroup" => "Group",
            "SchoolStatus" => "School",
            "BranchStatus" => "Branch",
            "EndEnrollment" => "Enrollment",
            "EndMembership" => "Membership",
            "AssignTeacher" => "Group",
            _ => "Membership",
        };
        var target = r.GroupId ?? r.TargetId;
        var rosters = new List<SchedulingRosterChange>();
        string? resourceKind = null;
        Guid? resourceId = null;
        var reduces =
            r.Kind is "EndEnrollment" or "EndMembership" or "AssignTeacher"
            || r.Kind is "SchoolStatus" or "BranchStatus" && r.Status == "Inactive";
        if (r.Kind is "AssignGroup" or "RemoveGroup")
        {
            var impacts = await scheduling.ImpactsAsync(row.SchoolId, "Group", target, row.EffectiveFrom, ct);
            await using var transaction = await unitOfWork.BeginTransactionAsync(row.SchoolId, false, ct);
            var group = (await trainingGroupRepository.FindAsync(target, ct))!;
            var members = await trainingGroupRepository.ListAssociationsOfGroupAsync(target, ct);
            var enrollments = await enrollmentRepository.ListAsync(ct);
            foreach (var lesson in impacts)
            {
                var participants = members
                    .Where(x =>
                        x.EnrollmentId != r.TargetId
                        && SchoolRules.Covers(x.JoinedAt, x.LeftAt, lesson.StartsAt, lesson.EndsAt)
                    )
                    .Select(x => enrollments.Single(e => e.EnrollmentId == x.EnrollmentId))
                    .Where(e => SchoolRules.Covers(e.StartedAt, e.EndedAt, lesson.StartsAt, lesson.EndsAt))
                    .Select(e => new SchedulingParticipant(e.EnrollmentId, e.StudentId))
                    .ToList();
                if (r.Kind == "AssignGroup")
                {
                    var added = enrollments.Single(e => e.EnrollmentId == r.TargetId);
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
        }
        if (reduces)
        {
            await using var transaction = await unitOfWork.BeginTransactionAsync(row.SchoolId, false, ct);
            if (r.Kind == "EndEnrollment")
            {
                resourceKind = "Student";
                resourceId = (await enrollmentRepository.FindAsync(r.TargetId, ct))!.StudentId;
            }
            if (r.Kind == "EndMembership")
            {
                var membership = (await membershipRepository.FindAsync(r.TargetId, ct))!;
                if (r.TeacherId is Guid teacher)
                {
                    resourceKind = "Instructor";
                    resourceId = teacher;
                }
                else if (r.StudentId is Guid student)
                {
                    resourceKind = "Student";
                    resourceId = student;
                }
                else if (membership.Role != SchoolRole.Administrator)
                {
                    kind = "School";
                    target = row.SchoolId;
                }
            }
        }
        return new(
            row.SchoolId,
            row.OperationId,
            row.ActorUserId,
            row.BeforeRevision,
            row.AfterRevision,
            kind,
            target,
            row.EffectiveFrom,
            reduces,
            resourceKind,
            resourceId,
            rosters.ToArray()
        );
    }

    public async Task<SchoolChangeRequest> ResolveMembershipResourceAsync(
        Guid school,
        SchoolChangeRequest request,
        SchoolActor actor,
        CancellationToken ct
    )
    {
        SchoolMembership member;
        Guid[] candidates;
        await using (var read = await unitOfWork.BeginTransactionAsync(school, false, ct))
        {
            var roles = await membershipRepository.ListOfUserAsync(actor.UserId, ct);
            if (
                !access.IsPlatformOperator(actor.UserId)
                && !roles.Any(x => x.Role == SchoolRole.Administrator && SchoolRules.Effective(x, clock.GetUtcNow()))
            )
            {
                throw new NotFoundException(FailureReasons.NotFound);
            }

            member = await membershipRepository.FindAsync(request.TargetId, ct)
                ?? throw new NotFoundException(FailureReasons.NotFound);
            candidates =
                member.Role == SchoolRole.Student
                    ? (await enrollmentRepository.ListAsync(ct)).Select(x => x.StudentId).Distinct().ToArray()
                : member.Role == SchoolRole.Teacher
                    ? (await trainingGroupRepository.ListTeacherAssignmentsAsync(ct))
                        .Select(x => x.TeacherId)
                        .Distinct()
                        .ToArray()
                : [];
        }
        if (member.Role == SchoolRole.Teacher)
        {
            candidates = candidates
                .Concat(
                    (await scheduling.ImpactsAsync(school, "School", school, clock.GetUtcNow(), ct)).Select(x =>
                        x.TeacherId
                    )
                )
                .Distinct()
                .ToArray();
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
        return request with { UserId = member.UserId };
    }
}
