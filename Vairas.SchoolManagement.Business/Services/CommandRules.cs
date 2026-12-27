namespace Vairas.SchoolManagement.Business.Services;

/// <summary>What holds for every command: who sends it and how two sendings of it are told to be the same.</summary>
public static class CommandRules
{
    /// <summary>What is known about the actor was confirmed by the owner of users for a short time only.</summary>
    public static void Fresh(SchoolActor actor, DateTimeOffset now)
    {
        SchoolRules.Id(actor.UserId);
        if (actor.ValidUntil <= now)
        {
            throw new ServiceUnavailableException(FailureReasons.DependencyUnavailable);
        }
    }

    /// <summary>
    /// The request is hashed as its record is written, property names included, so a command keeps its fingerprint
    /// only while the record keeps its shape.
    /// </summary>
    public static string Fingerprint<T>(string command, Guid? id, T request, SchoolActor actor)
    {
        return Convert.ToHexStringLower(
            SHA256.HashData(
                JsonSerializer.SerializeToUtf8Bytes(
                    new
                    {
                        version = 1,
                        command,
                        id,
                        request,
                        actor.UserId,
                        channel = "Web",
                    }
                )
            )
        );
    }
}
