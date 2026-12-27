namespace Vairas.SchoolManagement.Domain.Tests.Constants;

[TestFixture, Category("Unit")]
public sealed class FailureReasonsTests
{
    private static IEnumerable<FailureReason> Reasons()
    {
        return typeof(FailureReasons)
            .GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(x => x.FieldType == typeof(FailureReason))
            .Select(x => (FailureReason)x.GetValue(null)!);
    }

    [Test]
    public void Every_reason_has_a_code_in_capitals_and_a_sentence()
    {
        var reasons = Reasons().ToArray();

        Assert.That(reasons, Is.Not.Empty);
        Assert.Multiple(() =>
        {
            foreach (var reason in reasons)
            {
                Assert.That(reason.Code, Does.Match("^[A-Z][A-Z0-9_]*$"));
                Assert.That(reason.Message, Is.Not.Empty.And.EndsWith("."), reason.Code);
            }
        });
    }

    [Test]
    public void The_reasons_other_services_and_the_web_client_rely_on_keep_their_codes()
    {
        Assert.Multiple(() =>
        {
            Assert.That(FailureReasons.ValidationFailed.Code, Is.EqualTo("VALIDATION_FAILED"));
            Assert.That(FailureReasons.AccessDenied.Code, Is.EqualTo("ACCESS_DENIED"));
            Assert.That(FailureReasons.NotFound.Code, Is.EqualTo("NOT_FOUND"));
            Assert.That(FailureReasons.RevisionConflict.Code, Is.EqualTo("REVISION_CONFLICT"));
            Assert.That(FailureReasons.InvitationTerminal.Code, Is.EqualTo("INVITATION_TERMINAL"));
            Assert.That(FailureReasons.InvitationExpired.Code, Is.EqualTo("INVITATION_EXPIRED"));
            Assert.That(FailureReasons.IdentityUnresolved.Code, Is.EqualTo("IDENTITY_UNRESOLVED"));
            Assert.That(
                FailureReasons.ActivationIntegrationNotReady.Code,
                Is.EqualTo("ACTIVATION_INTEGRATION_NOT_READY")
            );
            Assert.That(FailureReasons.DependencyUnavailable.Code, Is.EqualTo("DEPENDENCY_UNAVAILABLE"));
        });
    }

    [Test]
    public void A_recorded_rejection_answers_the_outcome_the_operation_kept()
    {
        Assert.That(FailureReasons.RecordedRejection("SCHEDULING_REJECTED").Code, Is.EqualTo("SCHEDULING_REJECTED"));
    }
}
