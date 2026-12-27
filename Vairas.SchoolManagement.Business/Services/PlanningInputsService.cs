namespace Vairas.SchoolManagement.Business.Services;

public sealed class PlanningInputsService(
    IUnitOfWork unitOfWork,
    IEnrollmentRepository enrollmentRepository,
    ITrainingGroupRepository trainingGroupRepository,
    ISchoolAdmission admission
) : IPlanningInputsService
{
    public async Task<PlanningInputsResponse> PlanningAsync(Guid school, SchoolActor actor, CancellationToken ct)
    {
        await using var transaction = await admission.OpenAsync(school, actor, administrator: true, write: false, ct);
        var now = await unitOfWork.NowAsync(ct);
        // AC-007: only what School itself knows is reported here. What Scheduling and Learning Tracking say about one draft
        // is kept with that draft (its missing items); this read never claims a gap it has not established.
        var missing = new List<string>();
        var groups = await trainingGroupRepository.ListCurrentAsync(now, ct);
        var enrollments = await enrollmentRepository.ListActiveAsync(ct);
        var memberships = await trainingGroupRepository.ListCurrentAssociationsAsync(now, ct);
        if (groups.Count == 0)
        {
            missing.Add("TrainingGroups");
        }

        if (enrollments.Count == 0)
        {
            missing.Add("ActiveEnrollments");
        }

        var gaps = enrollments
            .OrderBy(x => x.EnrollmentId)
            .Select(enrollment =>
            {
                var issues = new List<string>();
                var own = memberships
                    .Where(x => x.EnrollmentId == enrollment.EnrollmentId && groups.Any(g => g.GroupId == x.GroupId))
                    .ToArray();
                if (enrollment.StartedAt > now || enrollment.EndedAt <= now)
                {
                    issues.Add("EnrollmentNotEffective");
                }

                if (own.Length == 0)
                {
                    issues.Add("TrainingGroup");
                }

                if (own.Length == 0 || own.Any(x => x.AssociationProgramVersionId == Guid.Empty))
                {
                    issues.Add("ProgrammeAssociation");
                }

                if (
                    own.Any(x =>
                        groups.Any(g =>
                            g.GroupId == x.GroupId
                            && g.CategoryCode != null
                            && g.CategoryCode != enrollment.CategoryCode
                        )
                    )
                )
                {
                    issues.Add("GroupCategoryMismatch");
                }

                return new EnrollmentPlanningInputsResponse(enrollment.EnrollmentId, issues);
            })
            .ToArray();
        return new(school, missing.Count == 0 && gaps.All(x => x.MissingItems.Count == 0), missing)
        {
            Enrollments = gaps,
        };
    }
}
