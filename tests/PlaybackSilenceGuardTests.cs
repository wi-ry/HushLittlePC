using HushLittlePC;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace HushLittlePC.Tests;

[TestClass]
public class PlaybackSilenceGuardTests
{
    static readonly TimeSpan GracePeriod = TimeSpan.FromSeconds(5);
    static readonly DateTimeOffset Start = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    [TestMethod]
    public void IsPlaying_BriefSilence_RemainsPlayingDuringGracePeriod()
    {
        var guard = new PlaybackSilenceGuard(GracePeriod);

        Assert.IsTrue(guard.IsPlaying(meterReportsPlaying: false, Start));
        Assert.IsTrue(guard.IsPlaying(meterReportsPlaying: false, Start.AddSeconds(4)));
    }

    [TestMethod]
    public void IsPlaying_ContinuousSilence_StopsAfterGracePeriod()
    {
        var guard = new PlaybackSilenceGuard(GracePeriod);

        Assert.IsTrue(guard.IsPlaying(meterReportsPlaying: false, Start));
        Assert.IsFalse(guard.IsPlaying(meterReportsPlaying: false, Start.Add(GracePeriod)));
    }

    [TestMethod]
    public void IsPlaying_AudioReturns_ResetsSilencePeriod()
    {
        var guard = new PlaybackSilenceGuard(GracePeriod);

        Assert.IsTrue(guard.IsPlaying(meterReportsPlaying: false, Start));
        Assert.IsTrue(guard.IsPlaying(meterReportsPlaying: true, Start.AddSeconds(2)));
        Assert.IsTrue(guard.IsPlaying(meterReportsPlaying: false, Start.AddSeconds(10)));
    }

    [TestMethod]
    public void Reset_ClearsPreviousSilencePeriod()
    {
        var guard = new PlaybackSilenceGuard(GracePeriod);

        Assert.IsTrue(guard.IsPlaying(meterReportsPlaying: false, Start));
        guard.Reset();

        Assert.IsTrue(guard.IsPlaying(meterReportsPlaying: false, Start.AddSeconds(10)));
    }
}
