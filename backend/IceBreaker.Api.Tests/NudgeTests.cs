using IceBreaker.Api.Domain;

namespace IceBreaker.Api.Tests;

public class NudgeTests
{
    private static readonly Guid MessageId = Guid.NewGuid();

    [Fact]
    public void Create_WithNoTriggerTypes_Throws()
    {
        Assert.Throws<NudgeValidationException>(
            () => Nudge.Create(MessageId, new HashSet<string>(), "uitleg", "advies"));
    }

    [Fact]
    public void Create_WithEmptyExplanation_Throws()
    {
        Assert.Throws<NudgeValidationException>(
            () => Nudge.Create(MessageId, new HashSet<string> { NudgeTriggerType.VlakkeVraag }, " ", "advies"));
    }

    [Fact]
    public void Create_WithEmptySuggestion_Throws()
    {
        Assert.Throws<NudgeValidationException>(
            () => Nudge.Create(MessageId, new HashSet<string> { NudgeTriggerType.VlakkeVraag }, "uitleg", " "));
    }

    [Fact]
    public void Create_WithSingleTrigger_Succeeds()
    {
        var nudge = Nudge.Create(
            MessageId, new HashSet<string> { NudgeTriggerType.VlakkeVraag }, "uitleg", "advies");

        Assert.Contains(NudgeTriggerType.VlakkeVraag, nudge.TriggerTypes);
        Assert.Single(nudge.TriggerTypes);
    }

    [Fact]
    public void Create_WithBothTriggers_ProducesOneCombinedNudge()
    {
        var triggers = new HashSet<string> { NudgeTriggerType.VastgelopenGesprek, NudgeTriggerType.VlakkeVraag };

        var nudge = Nudge.Create(MessageId, triggers, "uitleg", "advies");

        Assert.Equal(2, nudge.TriggerTypes.Count);
        Assert.Contains(NudgeTriggerType.VastgelopenGesprek, nudge.TriggerTypes);
        Assert.Contains(NudgeTriggerType.VlakkeVraag, nudge.TriggerTypes);
    }

    [Fact]
    public void AttachNudge_OnPersonaMessage_Throws()
    {
        var message = Message.Create(Guid.NewGuid(), MessageSender.Persona, "Hallo!");
        var nudge = Nudge.Create(message.Id, new HashSet<string> { NudgeTriggerType.VlakkeVraag }, "uitleg", "advies");

        Assert.Throws<NudgeValidationException>(() => message.AttachNudge(nudge));
    }

    [Fact]
    public void AttachNudge_OnUserMessage_Succeeds()
    {
        var message = Message.Create(Guid.NewGuid(), MessageSender.User, "Hoe gaat het?");
        var nudge = Nudge.Create(message.Id, new HashSet<string> { NudgeTriggerType.VlakkeVraag }, "uitleg", "advies");

        message.AttachNudge(nudge);

        Assert.Same(nudge, message.Nudge);
    }

    [Fact]
    public void AttachNudge_WhenAlreadyAttached_Throws()
    {
        var message = Message.Create(Guid.NewGuid(), MessageSender.User, "Hoe gaat het?");
        message.AttachNudge(Nudge.Create(message.Id, new HashSet<string> { NudgeTriggerType.VlakkeVraag }, "a", "b"));

        Assert.Throws<NudgeValidationException>(
            () => message.AttachNudge(Nudge.Create(message.Id, new HashSet<string> { NudgeTriggerType.VlakkeVraag }, "c", "d")));
    }
}
