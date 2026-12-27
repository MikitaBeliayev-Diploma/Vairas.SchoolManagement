namespace Vairas.SchoolManagement.Business.Mappings;

public static class TrainingGroupMappings
{
    public static GroupDto ToDto(this TrainingGroup group)
    {
        return new(
            group.GroupId,
            group.SchoolId,
            group.BranchId,
            group.Name,
            group.CategoryCode,
            group.StartedAt,
            group.EndedAt,
            group.Revision,
            group.MembershipRevision
        );
    }
}
