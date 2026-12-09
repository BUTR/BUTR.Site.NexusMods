using FluentValidation;

namespace BUTR.Site.NexusMods.Application.Eventing.Options;

public sealed class EventingOptionsValidator : AbstractValidator<EventingOptions>
{
    public EventingOptionsValidator()
    {
        RuleFor(x => x.DeliveryBatchSize).GreaterThan(0);
        RuleFor(x => x.MaxDeliveryAttempts).GreaterThan(0);
        RuleFor(x => x.AutoDisableThreshold).GreaterThan(0);
        RuleFor(x => x.SucceededRetentionDays).GreaterThanOrEqualTo(0);
        RuleFor(x => x.DeadRetentionDays).GreaterThanOrEqualTo(0);
        RuleFor(x => x.EventRetentionDays).GreaterThanOrEqualTo(0);
    }
}

public sealed record EventingOptions
{
    public bool AllowInsecureWebhookUrls { get; init; } = false;
    public int DeliveryBatchSize { get; init; } = 100;
    public int MaxDeliveryAttempts { get; init; } = 8;
    public int AutoDisableThreshold { get; init; } = 10;
    public int SucceededRetentionDays { get; init; } = 7;
    public int DeadRetentionDays { get; init; } = 30;
    public int EventRetentionDays { get; init; } = 30;
}