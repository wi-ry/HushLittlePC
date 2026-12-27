namespace HushLittlePC;

/// <summary>The playback-device operations used by <see cref="IdleMonitor"/>.</summary>
interface IPlaybackDevices
{
    (string Id, bool IsMuted)? GetDefaultMuteState();
    (string Id, string Name, bool WasMuted)? MuteDefault();
    (string Name, bool WasMuted)? MuteDeviceById(string deviceId);
    void SetMuteById(string deviceId, bool mute);
    PlaybackStatus GetPlaybackStatus();
}
