using BUTR.Site.NexusMods.Application.Eventing.Commands.CreateWebhookSubscription;
using BUTR.Site.NexusMods.Application.Eventing.Commands.UpdateWebhookSubscription;
using BUTR.Site.NexusMods.Application.Eventing.Options;
using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Server.Tests.Eventing;

public sealed class WebhookSubscriptionValidationTests
{
    private static CreateWebhookSubscriptionCommandValidator CreateValidator() =>
        new(Microsoft.Extensions.Options.Options.Create(new EventingOptions { AllowInsecureWebhookUrls = false }));

    private static bool IsValid(string name, string url) => CreateValidator().Validate(new CreateWebhookSubscriptionCommand(name, url)).IsValid;

    [Fact]
    public void OrdinaryNameAndUrl_AreValid() => Assert.True(IsValid("My hook", "https://hooks.example.com/butr"));

    [Theory]
    [InlineData("bad\0name")]
    [InlineData("line\nbreak")]
    [InlineData("tab\tname")]
    [InlineData("   ")]
    public void NameWithControlCharactersOrBlank_IsRejected(string name) => Assert.False(IsValid(name, "https://hooks.example.com/"));

    [Fact]
    public void OverlongName_IsRejected() => Assert.False(IsValid(new string('n', 257), "https://hooks.example.com/"));

    [Theory]
    [InlineData("https://user:pass@hooks.example.com/")]
    [InlineData("https://token@hooks.example.com/")]
    [InlineData("http://hooks.example.com/")]
    [InlineData("not a url")]
    public void UrlWithCredentialsOrWrongScheme_IsRejected(string url) => Assert.False(IsValid("hook", url));

    [Fact]
    public void UrlLongerThan2048_IsRejected() => Assert.False(IsValid("hook", "https://hooks.example.com/" + new string('a', 2048)));

    [Fact]
    public void UrlWithSurroundingWhitespace_IsAcceptedAndNormalised()
    {
        Assert.True(IsValid("hook", "  https://hooks.example.com/x \n"));
        Assert.Equal("https://hooks.example.com/x", WebhookRules.NormalizeUrl("  https://hooks.example.com/x \n"));
    }

    [Fact]
    public void Update_AppliesTheSameRules()
    {
        var validator = new UpdateWebhookSubscriptionCommandValidator(Microsoft.Extensions.Options.Options.Create(new EventingOptions { AllowInsecureWebhookUrls = false }));
        var id = WebhookSubscriptionId.From(Guid.NewGuid());

        Assert.False(validator.Validate(new UpdateWebhookSubscriptionCommand(id, "bad\0name", "https://hooks.example.com/", true)).IsValid);
        Assert.False(validator.Validate(new UpdateWebhookSubscriptionCommand(id, "hook", "https://u:p@hooks.example.com/", true)).IsValid);
        Assert.True(validator.Validate(new UpdateWebhookSubscriptionCommand(id, "hook", "https://hooks.example.com/", true)).IsValid);
    }
}
