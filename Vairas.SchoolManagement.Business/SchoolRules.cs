using System.Security.Cryptography;
using System.Text.Json;
using Vairas.SchoolManagement.Domain;

namespace Vairas.SchoolManagement.Business;

public static class SchoolRules
{
    public static void Id(Guid id)
    {
        if (id == Guid.Empty)
        {
            throw new BadRequestException(FailureReasons.ValidationFailed);
        }
    }

    public static void Revision(long? revision)
    {
        if (revision is null or <= 0)
        {
            throw new BadRequestException(FailureReasons.ValidationFailed);
        }
    }

    public static string Text(string? text, int max) =>
        text is null || string.IsNullOrWhiteSpace(text) || text.Trim().Length > max
            ? throw new BadRequestException(FailureReasons.ValidationFailed)
            : text.Trim();

    public static string? Optional(string? text, int max) => text is null ? null : Text(text, max);

    /// <summary>
    /// The driving licence categories of Directive 2006/126/EC, Article 4. An enrollment names exactly one of them; any other
    /// text is an inconsistent category (AC-002), not a new category.
    /// </summary>
    public static readonly IReadOnlySet<string> LicenceCategories = new HashSet<string>(StringComparer.Ordinal)
    {
        "AM",
        "A1",
        "A2",
        "A",
        "B1",
        "B",
        "BE",
        "C1",
        "C1E",
        "C",
        "CE",
        "D1",
        "D1E",
        "D",
        "DE",
    };

    /// <summary>US-001 / AC-002: reject an enrollment request naming every invalid field; nothing is created.</summary>
    public static void EnrollmentFields(CreateEnrollmentRequest? request)
    {
        var fields = new List<string>();
        if (request is null || request.StudentId == Guid.Empty)
        {
            fields.Add("studentId");
        }

        if (
            request is null
            || string.IsNullOrWhiteSpace(request.LicenseCategory)
            || !LicenceCategories.Contains(request.LicenseCategory.Trim())
        )
        {
            fields.Add("licenseCategory");
        }

        if (fields.Count > 0)
        {
            throw new BadRequestException(FailureReasons.ValidationFailed, fields);
        }
    }

    public static void Fresh(SchoolActor actor, DateTimeOffset now)
    {
        Id(actor.UserId);
        if (actor.ValidUntil <= now)
        {
            throw new ServiceUnavailableException(FailureReasons.DependencyUnavailable);
        }
    }

    public static bool Covers(DateTimeOffset start, DateTimeOffset? end, DateTimeOffset from, DateTimeOffset to) =>
        start <= from && (end is null || end >= to);

    public static bool Effective(SchoolMembership row, DateTimeOffset now) =>
        row.StartedAt <= now && (row.EndedAt is null || row.EndedAt > now);

    public static void Interval(DateTimeOffset from, DateTimeOffset to)
    {
        if (from >= to || from.Year < 1900 || to.Year > 9998)
        {
            throw new BadRequestException(FailureReasons.ValidationFailed);
        }
    }

    public static string Fingerprint<T>(string command, Guid? id, T request, SchoolActor actor) =>
        Convert.ToHexStringLower(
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

    public static void Replay(SchoolOperation operation, string fingerprint, Guid actor)
    {
        if (operation.ActorUserId != actor || operation.RequestFingerprint != fingerprint)
        {
            throw new ConflictException(FailureReasons.OperationKeyReuse);
        }

        if (operation.Status == OperationStatus.Rejected)
        {
            throw new ConflictException(FailureReasons.RecordedRejection(operation.OutcomeCode));
        }

        if (operation.Status != OperationStatus.Committed)
        {
            throw new ServiceUnavailableException(FailureReasons.OutcomeUnknown);
        }
    }

    public static void Match(long expected, long actual)
    {
        if (expected != actual)
        {
            throw new ConflictException(FailureReasons.RevisionConflict);
        }
    }

    public static void Issue(IssueInvitationRequest request)
    {
        Id(request.TargetUserId);
        if (!Enum.IsDefined(request.Role))
        {
            throw new BadRequestException(FailureReasons.ValidationFailed);
        }

        if (request.Role == SchoolRole.Student)
        {
            Text(request.CategoryCode, 20);
        }
        else if (request.CategoryCode is not null)
        {
            throw new BadRequestException(FailureReasons.ValidationFailed);
        }
    }

    public static void Pending(SchoolInvitation invitation, DateTimeOffset now)
    {
        if (invitation.Status != InvitationStatus.Pending)
        {
            throw new ConflictException(FailureReasons.InvitationTerminal);
        }

        if (invitation.ExpiresAt <= now)
        {
            throw new GoneException(FailureReasons.InvitationExpired);
        }
    }

    public static InvitationResponse Invitation(SchoolInvitation i, OperationStatus? outcome, DateTimeOffset now) =>
        new(
            i.InvitationId,
            i.SchoolId,
            i.TargetUserId,
            i.Role,
            i.CategoryCode,
            i.Revision,
            i.CreatedAt,
            i.ExpiresAt,
            i.Status,
            i.Status == InvitationStatus.Pending && i.ExpiresAt <= now ? "Expired" : i.Status.ToString(),
            i.Status != InvitationStatus.Accepted ? "NotAccepted"
                : outcome == OperationStatus.Committed ? "Completed"
                : "PendingActivation",
            i.AcceptedAt,
            i.RevokedAt,
            i.AcceptedOperationId,
            i.ResultMembershipId,
            i.ResultEnrollmentId
        );

    public static BranchResponse Branch(Branch b) =>
        new(b.BranchId, b.SchoolId, b.Name, b.AddressLine, b.City, b.PostalCode, b.CountryCode, b.Status, b.Revision);

    public static GroupResponse Group(TrainingGroup g) =>
        new(
            g.GroupId,
            g.SchoolId,
            g.BranchId,
            g.Name,
            g.CategoryCode,
            g.StartedAt,
            g.EndedAt,
            g.Revision,
            g.MembershipRevision
        );

    public static EnrollmentResponse Enrollment(StudentEnrollment e) =>
        new(e.EnrollmentId, e.SchoolId, e.StudentId, e.CategoryCode, e.Status, e.Revision, e.StartedAt, e.EndedAt);
}
