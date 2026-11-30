using Barc.Core.Providers;
using Barc.Core.Text;

namespace Barc.Core.Tests.Text;

public sealed class KebabCaseTests
{
    [Theory]
    [InlineData(ProviderKind.DirectApi, "direct-api")]
    [InlineData(ProviderKind.CodingCli, "coding-cli")]
    [InlineData(BillingModel.EnterpriseContract, "enterprise-contract")]
    public void Enum_values_format_as_kebab_case<TEnum>(TEnum value, string expected)
        where TEnum : struct, Enum => Assert.Equal(expected, KebabCase.Format(value));

    [Fact]
    public void Parsing_is_exact_and_case_sensitive()
    {
        Assert.True(KebabCase.TryParse<ProviderKind>("agent-sdk", out var kind));
        Assert.Equal(ProviderKind.AgentSdk, kind);
        Assert.False(KebabCase.TryParse<ProviderKind>("Agent-SDK", out _));
        Assert.False(KebabCase.TryParse<ProviderKind>("AgentSdk", out _));
        Assert.False(KebabCase.TryParse<ProviderKind>("1", out _));
        Assert.False(KebabCase.TryParse<ProviderKind>(null, out _));
    }

    [Fact]
    public void Every_enum_member_round_trips()
    {
        foreach (var value in Enum.GetValues<AgentActivity>())
        {
            Assert.True(KebabCase.TryParse<AgentActivity>(KebabCase.Format(value), out var parsed));
            Assert.Equal(value, parsed);
        }
    }
}
