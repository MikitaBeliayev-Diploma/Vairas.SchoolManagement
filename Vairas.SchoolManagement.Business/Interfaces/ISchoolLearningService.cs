namespace Vairas.SchoolManagement.Business.Interfaces;

public interface ISchoolLearningService
{
    Task<LearningAuthorityDto> AuthorityAsync(CheckLearningAuthorityCommand request, CancellationToken ct);
    Task<LearningPlanningResourcesDto> ResourcesAsync(ListPlanningResourcesCommand request, CancellationToken ct);
}
