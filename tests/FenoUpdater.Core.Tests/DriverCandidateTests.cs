using FenoUpdater.Core.Models;
using static FenoUpdater.Core.Tests.TestData;

namespace FenoUpdater.Core.Tests;

public class DriverCandidateTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("ABCDEF")]
    [InlineData("59C67910DA5932058432F03E8140E1DA5E1E110E92048F7E14E245EE9C1ED9EF")] // must be lower-case
    [InlineData("zz67910da5932058432f03e8140e1da5e1e110e92048f7e14e245ee9c1ed9ef")]
    public void Non_windows_update_candidate_without_valid_sha256_cannot_be_created(string? sha256) =>
        Assert.Throws<ArgumentException>(() => Candidate(DriverSource.Dell, "1.0") with { Sha256 = sha256 });

    [Fact]
    public void Windows_update_candidate_may_omit_the_hash() =>
        Assert.Null((Candidate(DriverSource.WindowsUpdate, "1.0") with { Sha256 = null }).Sha256);
}
