namespace Vairas.SchoolManagement.Business.Services;

public static class CoordinationWire
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    public static string Save<T>(T value)
    {
        return JsonSerializer.Serialize(value, Json);
    }

    public static T Read<T>(string value)
    {
        return JsonSerializer.Deserialize<T>(value, Json)
            ?? throw new ServiceUnavailableException(FailureReasons.DependencyUnavailable);
    }
}
