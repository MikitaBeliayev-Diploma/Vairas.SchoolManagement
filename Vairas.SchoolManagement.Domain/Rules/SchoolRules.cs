namespace Vairas.SchoolManagement.Domain.Rules;

/// <summary>The checks of what a caller sent and the rules of memberships, invitations and repeated commands.</summary>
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

    public static string Text(string? text, int max)
    {
        return text is null || string.IsNullOrWhiteSpace(text) || text.Trim().Length > max
            ? throw new BadRequestException(FailureReasons.ValidationFailed)
            : text.Trim();
    }

    public static string? Optional(string? text, int max)
    {
        return text is null ? null : Text(text, max);
    }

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
    public static void EnrollmentFields(Guid? studentId, string? licenseCategory)
    {
        var fields = new List<string>();
        if (studentId is null || studentId == Guid.Empty)
        {
            fields.Add("studentId");
        }

        if (string.IsNullOrWhiteSpace(licenseCategory) || !LicenceCategories.Contains(licenseCategory.Trim()))
        {
            fields.Add("licenseCategory");
        }

        if (fields.Count > 0)
        {
            throw new BadRequestException(FailureReasons.ValidationFailed, fields);
        }
    }

    public static bool Covers(DateTimeOffset start, DateTimeOffset? end, DateTimeOffset from, DateTimeOffset to)
    {
        return start <= from && (end is null || end >= to);
    }

    public static bool Effective(SchoolMembership row, DateTimeOffset now)
    {
        return Effective(row.StartedAt, row.EndedAt, now);
    }

    /// <summary>Something that started and may have ended is in effect from its start up to, not including, its end.</summary>
    public static bool Effective(DateTimeOffset startedAt, DateTimeOffset? endedAt, DateTimeOffset now)
    {
        return startedAt <= now && (endedAt is null || endedAt > now);
    }

    public static void Interval(DateTimeOffset from, DateTimeOffset to)
    {
        if (from >= to || from.Year < 1900 || to.Year > 9998)
        {
            throw new BadRequestException(FailureReasons.ValidationFailed);
        }
    }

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

    /// <summary>An invitation of a learner names the category to learn; an invitation of staff names none.</summary>
    public static void InvitationFields(Guid targetUserId, SchoolRole role, string? categoryCode)
    {
        Id(targetUserId);
        if (!Enum.IsDefined(role))
        {
            throw new BadRequestException(FailureReasons.ValidationFailed);
        }

        if (role == SchoolRole.Student)
        {
            Text(categoryCode, 20);
        }
        else if (categoryCode is not null)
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
}
