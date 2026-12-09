using BUTR.Site.NexusMods.Application.AppUser.Services;
using BUTR.Site.NexusMods.Domain.Primitives;

using System.ComponentModel;
using System.Text.Json;

namespace BUTR.Site.NexusMods.Server.Tests.AppUser;

/// <summary>
/// A caller may grant or revoke only roles strictly below their own, so tenant administrators cannot act on each
/// other; super administrators outrank everything.
/// </summary>
public sealed class RoleGrantRulesTests
{
    [Fact]
    public void Administrator_GrantsModerator_ButNotAdministrator()
    {
        Assert.Null(RoleGrantService.CheckGrant(ApplicationRole.Administrator, ApplicationRole.Moderator));
        Assert.NotNull(RoleGrantService.CheckGrant(ApplicationRole.Administrator, ApplicationRole.Administrator));
    }

    [Fact]
    public void SuperAdministrator_GrantsAdministrator()
    {
        Assert.Null(RoleGrantService.CheckGrant(ApplicationRole.SuperAdministrator, ApplicationRole.Administrator));
    }

    [Fact]
    public void Moderator_GrantsNothing()
    {
        Assert.NotNull(RoleGrantService.CheckGrant(ApplicationRole.Moderator, ApplicationRole.Moderator));
    }

    [Fact]
    public void Administrator_CannotRevokeOrDemoteAPeerAdministrator()
    {
        Assert.NotNull(RoleGrantService.CheckRevoke(ApplicationRole.Administrator, ApplicationRole.Administrator, role: null));
        Assert.NotNull(RoleGrantService.CheckRevoke(ApplicationRole.Administrator, ApplicationRole.Administrator, ApplicationRole.Administrator));
        Assert.NotNull(RoleGrantService.CheckRevoke(ApplicationRole.Administrator, ApplicationRole.Administrator, ApplicationRole.Moderator));
    }

    [Fact]
    public void Administrator_RevokesAModerator()
    {
        Assert.Null(RoleGrantService.CheckRevoke(ApplicationRole.Administrator, ApplicationRole.Moderator, role: null));
        Assert.Null(RoleGrantService.CheckRevoke(ApplicationRole.Administrator, ApplicationRole.Moderator, ApplicationRole.Moderator));
    }

    [Fact]
    public void SuperAdministrator_RevokesAnAdministrator()
    {
        Assert.Null(RoleGrantService.CheckRevoke(ApplicationRole.SuperAdministrator, ApplicationRole.Administrator, ApplicationRole.Administrator));
    }

    [Theory]
    [InlineData("\"Administrator\"")]
    [InlineData("\"ADMINISTRATOR\"")]
    [InlineData("\"administrator\"")]
    public void Role_DeserializesCaseInsensitively(string json)
    {
        Assert.Equal(ApplicationRole.Administrator, JsonSerializer.Deserialize<ApplicationRole>(json));
    }

    [Fact]
    public void Role_FromQueryStringIsCaseInsensitive()
    {
        var converted = TypeDescriptor.GetConverter(typeof(ApplicationRole)).ConvertFrom("Moderator");

        Assert.Equal(ApplicationRole.Moderator, converted);
    }
}
