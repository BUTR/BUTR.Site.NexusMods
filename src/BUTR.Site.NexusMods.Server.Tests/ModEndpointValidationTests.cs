using BUTR.Site.NexusMods.Application.Mod;
using BUTR.Site.NexusMods.Application.Mod.Commands.AddModToModule;
using BUTR.Site.NexusMods.Application.Mod.Commands.LinkListingToUser;
using BUTR.Site.NexusMods.Application.Mod.Services;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;

using Microsoft.Extensions.DependencyInjection;

namespace BUTR.Site.NexusMods.Server.Tests;

public sealed class ModEndpointValidationTests
{
    [Theory]
    [InlineData(ModProviderType.None)]
    [InlineData((ModProviderType) (-1))]
    [InlineData((ModProviderType) 99)]
    public void UnknownProvider_IsRejected(ModProviderType provider)
    {
        Assert.False(new LinkListingToUserCommandValidator().Validate(new LinkListingToUserCommand(provider, ModProviderModId.From("1"))).IsValid);
        Assert.False(new AddModToModuleCommandValidator().Validate(new AddModToModuleCommand(provider, ModProviderModId.From("1"), ModuleId.From("Some.Module"))).IsValid);
    }

    [Fact]
    public void KnownProvider_IsAccepted() =>
        Assert.True(new AddModToModuleCommandValidator().Validate(new AddModToModuleCommand(ModProviderType.NexusModsMod, ModProviderModId.From("1"), ModuleId.From("Some.Module"))).IsValid);

    [Fact]
    public void BlankModuleId_IsRejected() =>
        Assert.False(new AddModToModuleCommandValidator().Validate(new AddModToModuleCommand(ModProviderType.NexusModsMod, ModProviderModId.From("1"), ModuleId.From(" "))).IsValid);

    [Fact]
    public void Resolver_ProviderWithoutVerifier_IsNull()
    {
        using var services = new ServiceCollection().BuildServiceProvider();

        Assert.Null(new ModListingVerifierResolver(services).Get(ModProviderType.None));
    }

    [Fact]
    public void ProviderName_OverTheLimit_IsCut_WithoutSplittingASurrogatePair()
    {
        var name = new string('x', ModName.MaxLength - 1) + "\U0001F600" + "tail\0";

        var modName = ModNames.FromProvider(name);

        Assert.Equal(ModName.MaxLength - 1, modName.Value.Length);
        Assert.Equal("ab", ModNames.FromProvider("a\0b").Value);
    }
}
