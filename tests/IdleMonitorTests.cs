using HushLittlePC;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace HushLittlePC.Tests;

[TestClass]
public class IdleMonitorTests
{
    readonly Settings _settings = new() { UnmuteOnActivity = true };
    readonly FakeDevices _devices = new();
    TimeSpan _idle = TimeSpan.Zero;

    [TestMethod]
    public void MuteNow_IsNotUndoneByActivity()
    {
        var monitor = CreateMonitor();

        monitor.MuteNow();
        monitor.Tick();

        Assert.IsTrue(_devices.Muted["speakers"]);
    }

    [TestMethod]
    public void IdleMute_IsReversedOnActivity()
    {
        var monitor = CreateMonitor();

        GoIdle(monitor);
        Assert.IsTrue(_devices.Muted["speakers"]);
        Return(monitor);

        Assert.IsFalse(_devices.Muted["speakers"]);
    }

    [TestMethod]
    public void OutputChangeWhileIdle_MutesAndLaterRestoresBothDevices()
    {
        var monitor = CreateMonitor();
        GoIdle(monitor);

        _devices.Default = "headphones";
        monitor.Tick();
        Assert.IsTrue(_devices.Muted["headphones"]);
        Return(monitor);

        Assert.IsFalse(_devices.Muted["speakers"]);
        Assert.IsFalse(_devices.Muted["headphones"]);
    }

    [TestMethod]
    public void OutputChangeToUserMutedDevice_LeavesItMuted()
    {
        var monitor = CreateMonitor();
        GoIdle(monitor);

        _devices.Muted["headphones"] = true;
        _devices.Default = "headphones";
        monitor.Tick();
        Return(monitor);

        Assert.IsFalse(_devices.Muted["speakers"]);
        Assert.IsTrue(_devices.Muted["headphones"]);
    }

    [TestMethod]
    [DataRow(true, false)]
    [DataRow(false, true)]
    public void OutputChangeRule_IsReversedOnlyWhenAppliedWhileIdle(bool idle, bool staysMuted)
    {
        _settings.MuteOnDeviceChange = true;
        var monitor = CreateMonitor();
        _idle = idle ? TimeSpan.FromMinutes(_settings.IdleMinutes) : TimeSpan.Zero;

        _devices.Default = "headphones";
        monitor.OnOutputChanged("headphones");
        Return(monitor);

        Assert.AreEqual(staysMuted, _devices.Muted["headphones"]);
    }

    IdleMonitor CreateMonitor() => new(_settings, _devices, () => _idle);

    void GoIdle(IdleMonitor monitor)
    {
        _idle = TimeSpan.FromMinutes(_settings.IdleMinutes);
        monitor.Tick();
    }

    void Return(IdleMonitor monitor)
    {
        _idle = TimeSpan.Zero;
        monitor.Tick();
    }

    sealed class FakeDevices : IPlaybackDevices
    {
        public string Default = "speakers";
        public Dictionary<string, bool> Muted { get; } = new() { ["speakers"] = false, ["headphones"] = false };

        public (string Id, bool IsMuted)? GetDefaultMuteState() => (Default, Muted[Default]);

        public (string Id, string Name, bool WasMuted)? MuteDefault()
        {
            var wasMuted = Muted[Default];
            Muted[Default] = true;
            return (Default, Default, wasMuted);
        }

        public (string Name, bool WasMuted)? MuteDeviceById(string deviceId)
        {
            var wasMuted = Muted[deviceId];
            Muted[deviceId] = true;
            return (deviceId, wasMuted);
        }

        public void SetMuteById(string deviceId, bool mute) => Muted[deviceId] = mute;

        public PlaybackStatus GetPlaybackStatus() => new(true, Default, Default, 0f);
    }
}
