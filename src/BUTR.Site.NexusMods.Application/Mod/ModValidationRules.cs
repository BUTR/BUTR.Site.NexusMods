using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;

using FluentValidation;

namespace BUTR.Site.NexusMods.Application.Mod;

internal static class ModValidationRules
{
    private static readonly string ListingProviders = string.Join(", ", Enum.GetValues<ModProviderType>().Where(x => x != ModProviderType.None));

    public static IRuleBuilderOptions<T, ModProviderType> IsListingProvider<T>(this IRuleBuilder<T, ModProviderType> ruleBuilder) =>
        ruleBuilder
            .Must(x => x != ModProviderType.None && Enum.IsDefined(x))
            .WithMessage($"Provider must be one of: {ListingProviders}.");

    public static IRuleBuilderOptions<T, TEnum> IsDefinedEnum<T, TEnum>(this IRuleBuilder<T, TEnum> ruleBuilder) where TEnum : struct, Enum =>
        ruleBuilder
            .Must(x => Enum.IsDefined(x))
            .WithMessage($"{{PropertyName}} must be one of: {string.Join(", ", Enum.GetNames<TEnum>())}.");

    public static IRuleBuilderOptions<T, ModProviderModId> IsProviderModId<T>(this IRuleBuilder<T, ModProviderModId> ruleBuilder) =>
        ruleBuilder
            .Must(x => x.IsInitialized() && !string.IsNullOrWhiteSpace(x.Value))
            .WithMessage("A provider mod id is required.");

    public static IRuleBuilderOptions<T, ModuleId> IsModuleId<T>(this IRuleBuilder<T, ModuleId> ruleBuilder) =>
        ruleBuilder
            .Must(x => x.IsInitialized() && !string.IsNullOrWhiteSpace(x.Value))
            .WithMessage("A module id is required.");
}
