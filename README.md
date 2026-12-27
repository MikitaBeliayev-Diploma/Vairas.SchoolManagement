# Vairas School Management

Tenant owner of schools, branches, memberships, invitations, groups, enrollments, scheduling and learning
coordination, document-source reads and the assistant-access audit (ASP.NET Core 10, PostgreSQL, EF Core/Npgsql).
User Management owns global profiles; Authentication owns credentials; Scheduling and Learning own lessons and
teaching progress.

## Projects

| Project | Responsibility |
|---|---|
| `Vairas.SchoolManagement` | HTTP API: `Controllers/<Subject>` with their requests and responses, `Configuration/`, `Middleware/`, `Security/`, typed clients of the owner services in `Integrations/`, `Workers/` |
| `Vairas.SchoolManagement.Business` | Services by subject, commands, DTOs, repository interfaces, events |
| `Vairas.SchoolManagement.Domain` | Entities with their state changes, rules, exceptions, the vocabulary of refusal reasons |
| `Vairas.SchoolManagement.Persistence` | `SchoolDbContext`, entity configurations, repositories, unit of work, migrations |
| `Vairas.SchoolManagement.Domain.Tests` | Unit tests of entities, rules and the reason vocabulary |
| `Vairas.SchoolManagement.Business.Tests` | Unit tests of the services on Moq doubles; no Docker |
| `Vairas.SchoolManagement.Tests` | The API on PostgreSQL (Testcontainers) with in-process Authentication and User Management, unit tests of API classes |

## Dependencies

PostgreSQL 17, Authentication, User Management; optionally Scheduling, Learning and a Service Bus broker for the
Learning outbox and the `UserDeactivated` inbox. Local origin `https://localhost:7200`.

## Essential configuration

Options are bound and validated at startup (`Configuration/OptionsConfiguration.cs`). Use `__` in environment variables.

| Section | Notes |
|---|---|
| `ConnectionStrings:SchoolManagement` | required, restricted runtime role |
| `ConnectionStrings:LearningDelivery` | separate delivery role, used only when the Learning outbox is enabled |
| `Authentication` | HTTPS `Authority`/`Issuer`, audiences, `WorkloadClients` allowlist |
| `Dependencies` | HTTPS `AuthBaseUrl`/`UserManagementBaseUrl`; `ClientId` and `ClientSecret` required |
| `Access` | `PlatformOperatorUserIds`, `LessonCorrectionUserIds` (no empty IDs) |
| `SchedulingDependency` | `Enabled`, `BaseUrl`, `LearningBaseUrl` |
| `LearningServiceBus`, `Inbox` | broker settings; disabled integrations need no credentials |

## Run locally

```powershell
dotnet run --project Vairas.SchoolManagement --launch-profile https
```

The complete local stack is started from `../local/Start.ps1`. Database roles, grants and the synthetic demo seed are
in `database/`; migrations are applied by the migration role, never on startup.

## Tests

```powershell
./scripts/verify.ps1 -SkipIntegration           # build, unit tests of three projects, 70 % coverage gates; no Docker
./scripts/verify.ps1                            # the same and the PostgreSQL / HTTP tests (Docker)
```

Domain is measured by `Domain.Tests` and Business by `Business.Tests`; each must reach 70 % of lines.

## Refusals

On `/api/v1` a refusal carries the code of its kind in `code` (`VALIDATION_FAILED`, `ACCESS_DENIED`, `NOT_FOUND`,
`RESOURCE_CONFLICT`, `RESOURCE_GONE`, `BUSINESS_RULE_REJECTED`, `DEPENDENCY_UNAVAILABLE`), the stable code of what
exactly was refused in `reason` and a sentence for a person in `title`. On `/internal/v1` `code` is the code of the
reason itself. The reasons are listed in `Domain/Constants/FailureReasons.cs`.

Contract notes: [CONTRACT-NOTES.md](CONTRACT-NOTES.md). API exports: `api/`. Extended notes, validation reports and
evidence: `../../Documentation/Communication/Api/school-management.openapi.yaml` (published contract) and `../../Documentation/Database/school-management/` (database).

## Tests and coverage

Requirements: .NET SDK 10 and Docker (PostgreSQL integration tests start a throw-away container via Testcontainers).

```powershell
dotnet test Vairas.SchoolManagement.slnx                  # unit + integration tests
dotnet test Vairas.SchoolManagement.slnx --collect:"XPlat Code Coverage" --settings coverage.runsettings --results-directory TestResults   # measure coverage
```

**Coverage report:** [docs/coverage/README.md](docs/coverage/README.md) (summary, per-assembly table, least covered files); machine-readable `docs/coverage/coverage-summary.json` and `docs/coverage/index.html` (per-file table). The raw cobertura XML of a local run is written to `TestResults/`.