namespace Vairas.SchoolManagement.Business.Mappings;

public static class SchoolCoordinationMappings
{
    /// <summary>The school is at the new revision once the change is applied here, and at the old one until then.</summary>
    public static SchoolChangeDto ToDto(this SchoolCoordination coordination)
    {
        return new(
            coordination.OperationId,
            coordination.SchoolId,
            coordination.State,
            coordination.ResultId,
            coordination.State is CoordinationStates.LocalApplied or CoordinationStates.Committed
                ? coordination.AfterRevision
                : coordination.BeforeRevision
        );
    }
}
