namespace Vairas.SchoolManagement.Business.Mappings;

public static class SchoolChangeMappings
{
    public static SchoolChangeResponse Response(SchoolCoordination x) =>
        new(
            x.OperationId,
            x.SchoolId,
            x.State,
            x.ResultId,
            x.State is "LocalApplied" or "Committed" ? x.AfterRevision : x.BeforeRevision
        );
}
