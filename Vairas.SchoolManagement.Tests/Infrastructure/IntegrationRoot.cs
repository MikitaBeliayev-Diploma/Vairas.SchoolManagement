namespace Vairas.SchoolManagement.Tests.Infrastructure;

/// <summary>Where the repository lies, found from the folder the tests run in.</summary>
public static class IntegrationRoot
{
    public static string Path
    {
        get
        {
            var candidate = System.IO.Path.GetFullPath(System.IO.Path.Combine(AppContext.BaseDirectory, "../../../.."));
            return Directory.Exists(System.IO.Path.Combine(candidate, "Vairas.SchoolManagement.Persistence"))
                ? candidate
                : System.IO.Path.GetFullPath(System.IO.Path.Combine(candidate, "../Vairas.SchoolManagement"));
        }
    }
}
