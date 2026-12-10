using BUTR.Site.NexusMods.Application.Eventing;

using Xunit;

namespace BUTR.Site.NexusMods.Server.Tests.Eventing;

public sealed class ApiKeyTokenTests
{
    [Fact]
    public void Generate_ProducesParseablePrefixedKey()
    {
        var key = ApiKeyToken.Generate();

        Assert.StartsWith("butr_", key.RawKey);
        Assert.Equal(ApiKeyToken.PrefixLength, key.Prefix.Length);
        Assert.StartsWith(key.Prefix, key.RawKey);
        Assert.Equal(ApiKeyToken.Hash(key.RawKey), key.Hash);
    }

    [Fact]
    public void Generate_ProducesUniqueKeys()
    {
        Assert.NotEqual(ApiKeyToken.Generate().RawKey, ApiKeyToken.Generate().RawKey);
    }

    [Fact]
    public void TryParse_ExtractsPrefix()
    {
        var key = ApiKeyToken.Generate();

        Assert.True(ApiKeyToken.TryParse(key.RawKey, out var prefix));
        Assert.Equal(key.Prefix, prefix);
    }

    [Theory]
    [InlineData("")]
    [InlineData("nope")]
    [InlineData("butr_")]
    public void TryParse_RejectsMalformed(string raw)
    {
        Assert.False(ApiKeyToken.TryParse(raw, out _));
    }

    [Fact]
    public void HashEquals_TrueForMatch_FalseForTamper()
    {
        var key = ApiKeyToken.Generate();

        Assert.True(ApiKeyToken.HashEquals(key.RawKey, key.Hash));
        Assert.False(ApiKeyToken.HashEquals(key.RawKey + "x", key.Hash));
    }
}