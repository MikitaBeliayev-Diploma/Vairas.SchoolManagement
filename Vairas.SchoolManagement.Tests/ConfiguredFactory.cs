extern alias Authentication;
extern alias UserManagement;
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Npgsql;
using NUnit.Framework;
using Testcontainers.PostgreSql;
using Vairas.Authentication.Business.Interfaces;
using Vairas.Authentication.Business.Models;
using Vairas.Authentication.Domain.Entities;
using Vairas.Authentication.Persistence.DataAccess;
using Vairas.SchoolManagement.Business;
using Vairas.SchoolManagement.Configuration.Options;
using Vairas.SchoolManagement.Domain;
using Vairas.SchoolManagement.Persistance;
using Vairas.UserManagement.Persistence.DataAccess;
using AuthHasher = Authentication::Vairas.Authentication.Security.Passwords.PasswordHasher;
using AuthProgram = Authentication::Program;
using AuthProtector = Vairas.Authentication.Business.Interfaces.ISecretProtector;
using TokenPair = Authentication::Vairas.Authentication.Controllers.Authentication.Responses.TokenPairResponse;
using UmDependencies = UserManagement::Vairas.UserManagement.Configuration.Options.DependencyOptions;
using UmJwt = UserManagement::Vairas.UserManagement.Configuration.Options.JwtOptions;
using UmOutbox = UserManagement::Vairas.UserManagement.Configuration.Options.OutboxOptions;
using UserProgram = UserManagement::Program;

namespace Vairas.SchoolManagement.Tests;

public sealed class ConfiguredFactory<T>(
    string contentRoot,
    Dictionary<string, string?> config,
    Action<IServiceCollection>? services = null
) : WebApplicationFactory<T>
    where T : class
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseContentRoot(contentRoot);
        builder.ConfigureAppConfiguration((_, c) => c.AddInMemoryCollection(config));
        // A service may read its connection string before the host is built; only host settings are visible that early.
        foreach (
            var (key, value) in config.Where(p => p.Key.StartsWith("ConnectionStrings:", StringComparison.Ordinal))
        )
        {
            builder.UseSetting(key, value);
        }

        builder.ConfigureLogging(l => l.ClearProviders());
        if (services is not null)
        {
            builder.ConfigureTestServices(services);
        }
    }
}
