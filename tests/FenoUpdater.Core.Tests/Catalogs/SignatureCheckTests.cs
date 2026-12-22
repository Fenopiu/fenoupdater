using FenoUpdater.Core.Catalogs;

namespace FenoUpdater.Core.Tests.Catalogs;

public class SignatureCheckTests
{
    [Theory]
    [InlineData("Dell Technologies Inc.", true)]
    [InlineData("dell technologies inc.", false)]
    [InlineData("Dell Technologies Inc. Evil", false)]
    [InlineData(null, false)]
    public void Matches_the_exact_organisation(string? organization, bool expected) =>
        Assert.Equal(expected, new SignatureCheck(true, organization, "CN=x").IsSignedBy("Dell Technologies Inc."));

    [Fact]
    public void Subject_text_is_never_used_for_the_decision() =>
        Assert.False(new SignatureCheck(true, "Evil", "CN=\"x, O=Dell Technologies Inc., y\", O=Evil").IsSignedBy("Dell Technologies Inc."));

    [Fact]
    public void Invalid_signature_never_matches() =>
        Assert.False(new SignatureCheck(false, "Dell Technologies Inc.", null).IsSignedBy("Dell Technologies Inc."));
}
