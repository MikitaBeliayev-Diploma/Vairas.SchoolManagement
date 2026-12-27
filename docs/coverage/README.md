# Vairas.SchoolManagement — code coverage

**Line coverage 72.7 %** (5323/7322 executable lines), branch coverage 59.36 % — threshold 70 % **met**. Generated 2026-12-27.

| Assembly | Line % | Lines | Branch % |
|---|---:|---:|---:|
| Vairas.SchoolManagement | 49.52 | 1176/2375 | 35.37 |
| Vairas.SchoolManagement.Business | 84.11 | 2964/3524 | 67.76 |
| Vairas.SchoolManagement.Domain | 100.0 | 370/370 | 84.29 |
| Vairas.SchoolManagement.Persistence | 77.21 | 813/1053 | 72.73 |

## How it was measured

- Tool: coverlet (`XPlat Code Coverage`) driven by `Backend/local/coverage.py`; settings `Vairas.SchoolManagement/coverage.runsettings` (migrations and test assemblies excluded).
- Test projects: `Vairas.SchoolManagement.Business.Tests`, `Vairas.SchoolManagement.Domain.Tests`, `Vairas.SchoolManagement.Tests`; line hits of all test projects of the service are merged (maximum per line), so shared code is never counted twice.
- Filter: `TestCategory!=Broker`. Broker tests need the Service Bus emulator and are executed (and passed) separately by `local/test_all.py`.
- The numbers are measured line coverage, not a statement about functional completeness; acceptance status is tracked in `Verification/ba-traceability.md` of the project workspace.

## Reproduce

```powershell
cd Backend
py -3 local/coverage.py --services Vairas.SchoolManagement --filter "TestCategory!=Broker" --threshold 70
```

## Files

`coverage-summary.json` (machine-readable, per file) and `index.html` (per-file table, lowest coverage first) are in this folder.

## Least covered files

| File | Line % | Lines |
|---|---:|---:|
| `Controllers/Assistant/AssistantAccessController.cs` | 0.0 | 0/4 |
| `Controllers/Documents/DocumentIntegrationController.cs` | 0.0 | 0/4 |
| `Controllers/Learning/LearningIntegrationController.cs` | 0.0 | 0/7 |
| `Controllers/MembershipReviews/MembershipReviewsController.cs` | 0.0 | 0/42 |
| `Controllers/Notifications/NotificationRecipientsController.cs` | 0.0 | 0/4 |
| `Controllers/Permissions/SchoolPermissionsController.cs` | 0.0 | 0/70 |
| `Controllers/Scheduling/SchedulingIntegrationController.cs` | 0.0 | 0/20 |
| `Integrations/IWorkloadTokenProvider.cs` | 0.0 | 0/3 |
