namespace Vairas.SchoolManagement.Tests.Workers;

[TestFixture, Category("Unit")]
public sealed class SchoolInboxWorkerTests
{
    private static VairasBaseException Error(TestDelegate action, string code)
    {
        var e = Expect.ThrowsBusiness(() => action())!;
        Assert.That(e.Reason.Code, Is.EqualTo(code));
        return e;
    }

    private static (string Id, BinaryData Body) Envelope(
        Action<Dictionary<string, object?>, Dictionary<string, object?>>? change = null
    )
    {
        var id = Guid.NewGuid();
        var user = Guid.NewGuid();
        var headers = new Dictionary<string, object?>
        {
            ["eventId"] = id,
            ["eventType"] = "UserDeactivated",
            ["eventVersion"] = 1,
            ["occurredAt"] = "2026-11-23T11:59:00Z",
            ["producer"] = "user",
            ["aggregateId"] = user,
            ["aggregateVersion"] = 2,
        };
        var payload = new Dictionary<string, object?> { ["userId"] = user, ["deactivatedAt"] = "2026-11-23T11:59:00Z" };
        change?.Invoke(headers, payload);
        return (id.ToString("D"), BinaryData.FromString(JsonSerializer.Serialize(new { headers, payload })));
    }

    [Test]
    public void Decode_accepts_only_a_consistent_user_management_envelope()
    {
        var (id, body) = Envelope();
        var message = SchoolInboxWorker.Decode(id, "UserDeactivated", body);
        Assert.That((message.EventId.ToString("D"), message.UserRevision), Is.EqualTo((id, 2L)));
        Assert.That(message.Fingerprint, Does.Match("^[0-9a-f]{64}$"));
        Error(
            () => SchoolInboxWorker.Decode(Guid.NewGuid().ToString("D"), "UserDeactivated", body),
            "VALIDATION_FAILED"
        );
        Error(() => SchoolInboxWorker.Decode(id, "UserCreated", body), "VALIDATION_FAILED");
        foreach (
            var change in new Action<Dictionary<string, object?>, Dictionary<string, object?>>[]
            {
                (h, _) => h["producer"] = "school",
                (h, _) => h["eventVersion"] = 2,
                (h, _) => h["aggregateId"] = Guid.NewGuid(),
                (h, _) => h["aggregateVersion"] = 0,
                (_, p) => p.Remove("userId"),
            }
        )
        {
            var (bad, badBody) = Envelope(change);
            Error(() => SchoolInboxWorker.Decode(bad, "UserDeactivated", badBody), "VALIDATION_FAILED");
        }
        Error(() => SchoolInboxWorker.Decode(id, "UserDeactivated", BinaryData.FromString("{")), "VALIDATION_FAILED");
        Error(
            () => SchoolInboxWorker.Decode(id, "UserDeactivated", BinaryData.FromString(new string(' ', 16385))),
            "VALIDATION_FAILED"
        );
    }
}
