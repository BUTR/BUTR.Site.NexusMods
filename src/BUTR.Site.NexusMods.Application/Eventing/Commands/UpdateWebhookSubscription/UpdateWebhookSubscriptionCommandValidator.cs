using BUTR.Site.NexusMods.Application.Eventing.Commands.CreateWebhookSubscription;
using BUTR.Site.NexusMods.Application.Eventing.Options;
using BUTR.Site.NexusMods.DependencyInjection;

using FluentValidation;

using Microsoft.Extensions.Options;

namespace BUTR.Site.NexusMods.Application.Eventing.Commands.UpdateWebhookSubscription;

[ScopedService<IValidator<UpdateWebhookSubscriptionCommand>>]
internal sealed class UpdateWebhookSubscriptionCommandValidator : AbstractValidator<UpdateWebhookSubscriptionCommand>
{
    public UpdateWebhookSubscriptionCommandValidator(IOptions<EventingOptions> options)
    {
        var allowInsecure = options.Value.AllowInsecureWebhookUrls;

        RuleFor(x => x.Name).IsValidWebhookName();
        RuleFor(x => x.Url).IsValidWebhookUrl(allowInsecure);
        RuleFor(x => x.EventTypes).IsKnownEventTypes();
    }
}