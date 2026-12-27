namespace HushLittlePC;

/// <summary>Applies the idle-muting policy to the current playback device.</summary>
sealed class IdleMonitor(Settings settings, IPlaybackDevices audio, Func<TimeSpan> getIdleTime)
{
    static readonly TimeSpan DiagnosticInterval = TimeSpan.FromSeconds(30);
    static readonly TimeSpan PlaybackSilenceGracePeriod = TimeSpan.FromSeconds(5);

    readonly PlaybackSilenceGuard _playbackSilenceGuard = new(PlaybackSilenceGracePeriod);
    // Devices muted by the idle or output-change rules; only these are unmuted on activity.
    readonly HashSet<string> _mutedByUs = new(StringComparer.Ordinal);
    DateTimeOffset _lastIdleDiagnosticAt;
    string? _lastIdleDiagnosticSignature;

    public event Action<string, string>? NotificationRequested;

    /// <summary>Mutes at the user's request. The app does not claim the mute, so it never undoes it.</summary>
    public void MuteNow()
    {
        if (audio.MuteDefault() is { } result)
            _mutedByUs.Remove(result.Id);
    }

    /// <summary>Applies the "mute when the output device changes" rule to the new default device.</summary>
    public void OnOutputChanged(string deviceId)
    {
        if (!IdleMutePolicy.ShouldMuteOnOutputChange(settings.Enabled, settings.MuteOnDeviceChange))
            return;

        if (audio.MuteDeviceById(deviceId) is not { WasMuted: false } device)
            return;

        // While the user is active this mute is left for them to undo; otherwise activity
        // would reverse it immediately.
        if (getIdleTime() >= TimeSpan.FromMinutes(settings.IdleMinutes))
            _mutedByUs.Add(deviceId);

        if (IdleMutePolicy.ShouldNotify(settings.ShowNotification, device.WasMuted))
            NotificationRequested?.Invoke($"Muted {device.Name} because the audio output changed.", deviceId);
    }

    public void Tick()
    {
        if (!settings.Enabled)
        {
            _playbackSilenceGuard.Reset();
            return;
        }

        var idle = getIdleTime();
        var idleThreshold = TimeSpan.FromMinutes(settings.IdleMinutes);
        var idleReached = idle >= idleThreshold;
        var current = idleReached ? audio.GetDefaultMuteState() : null;
        // Ownership is per device: while idle it matters whether the current device is ours;
        // on activity, whether any device is.
        var ownsMute = idleReached
            ? current is { } state && _mutedByUs.Contains(state.Id)
            : _mutedByUs.Count > 0;
        var deviceMuted = idleReached ? current?.IsMuted ?? false : ownsMute;

        PlaybackStatus? playbackStatus = null;
        var audioPlaying = false;
        if (idleReached && settings.SkipWhileAudioPlaying)
        {
            playbackStatus = audio.GetPlaybackStatus();
            if (playbackStatus is { Available: true } status)
            {
                if (settings.AdvancedAudioDetection)
                    audioPlaying = _playbackSilenceGuard.IsPlaying(status.IsPlaying, DateTimeOffset.UtcNow);
                else
                {
                    _playbackSilenceGuard.Reset();
                    audioPlaying = status.IsPlaying;
                }
            }
            else
            {
                _playbackSilenceGuard.Reset();
            }
        }
        else
        {
            _playbackSilenceGuard.Reset();
        }

        var decision = IdleMutePolicy.Evaluate(
            settings.Enabled,
            idle,
            idleThreshold,
            ownsMute,
            deviceMuted,
            settings.SkipWhileAudioPlaying,
            audioPlaying,
            settings.UnmuteOnActivity);

        if (idleReached)
            LogIdleDiagnostics(idle, idleThreshold, ownsMute, deviceMuted, playbackStatus, audioPlaying, decision);

        switch (decision.Action)
        {
            case IdleAction.Mute when current is not null:
                var device = audio.MuteDefault();
                if (device is not { } muted)
                    break;

                AppLog.Info($"Idle mute applied: device='{muted.Name}' id='{muted.Id}' wasAlreadyMuted={muted.WasMuted}.");
                if (muted.WasMuted)
                    break;

                _mutedByUs.Add(muted.Id);
                if (IdleMutePolicy.ShouldNotify(settings.ShowNotification, muted.WasMuted))
                    NotificationRequested?.Invoke($"Muted {muted.Name} after {settings.IdleMinutes} min of inactivity.", muted.Id);
                break;
            case IdleAction.Unmute:
                AppLog.Info("Idle policy requested unmute after user activity.");
                foreach (var deviceId in _mutedByUs)
                    audio.SetMuteById(deviceId, false);
                break;
        }

        if (decision.ClearMuteOwnership)
            _mutedByUs.Clear();
    }

    private void LogIdleDiagnostics(
        TimeSpan idle,
        TimeSpan idleThreshold,
        bool ownsMute,
        bool deviceMuted,
        PlaybackStatus? playbackStatus,
        bool audioPlaying,
        IdleDecision decision)
    {
        var now = DateTimeOffset.UtcNow;
        var meterReportsPlaying = playbackStatus?.IsPlaying == true;
        var signature = string.Join(
            "|",
            settings.SkipWhileAudioPlaying,
            settings.AdvancedAudioDetection,
            ownsMute,
            deviceMuted,
            meterReportsPlaying,
            audioPlaying,
            playbackStatus?.Available,
            playbackStatus?.DeviceId,
            decision.Action);

        if (signature == _lastIdleDiagnosticSignature &&
            _lastIdleDiagnosticAt != default &&
            now - _lastIdleDiagnosticAt < DiagnosticInterval)
        {
            return;
        }

        var audioDetails = playbackStatus is { } status
            ? status.Available
                ? $"available device='{status.DeviceName}' id='{status.DeviceId}' peak={status.PeakLevel:0.000000} meterPlaying={status.IsPlaying} policyPlaying={audioPlaying} threshold=0.001 advancedDetection={settings.AdvancedAudioDetection} silenceGrace={(settings.AdvancedAudioDetection ? PlaybackSilenceGracePeriod.TotalSeconds : 0):0}s"
                : "unavailable (see preceding audio-device warning for details)"
            : "not checked (Stay unmuted while audio is playing is disabled)";

        AppLog.Info(
            $"Idle decision: idle={idle.TotalSeconds:0.0}s threshold={idleThreshold.TotalSeconds:0.0}s " +
            $"settings[Enabled={settings.Enabled}, IdleMinutes={settings.IdleMinutes}, " +
            $"SkipWhileAudioPlaying={settings.SkipWhileAudioPlaying}, AdvancedAudioDetection={settings.AdvancedAudioDetection}, UnmuteOnActivity={settings.UnmuteOnActivity}] " +
            $"mutedByApp={ownsMute} deviceMuted={deviceMuted} audioMeter=[{audioDetails}] action={decision.Action}.");

        _lastIdleDiagnosticAt = now;
        _lastIdleDiagnosticSignature = signature;
    }

    private void LogIdleDiagnostics(
        TimeSpan idle,
        TimeSpan idleThreshold,
        bool deviceMuted,
        PlaybackStatus? playbackStatus,
        bool audioPlaying,
        IdleDecision decision)
    {
        var now = DateTimeOffset.UtcNow;
        var meterReportsPlaying = playbackStatus?.IsPlaying == true;
        var signature = string.Join(
            "|",
            settings.SkipWhileAudioPlaying,
            settings.AdvancedAudioDetection,
            _mutedByUs,
            deviceMuted,
            meterReportsPlaying,
            audioPlaying,
            playbackStatus?.Available,
            playbackStatus?.DeviceId,
            decision.Action);

        if (signature == _lastIdleDiagnosticSignature &&
            _lastIdleDiagnosticAt != default &&
            now - _lastIdleDiagnosticAt < DiagnosticInterval)
        {
            return;
        }

        var audioDetails = playbackStatus is { } status
            ? status.Available
                ? $"available device='{status.DeviceName}' id='{status.DeviceId}' peak={status.PeakLevel:0.000000} meterPlaying={status.IsPlaying} policyPlaying={audioPlaying} threshold=0.001 advancedDetection={settings.AdvancedAudioDetection} silenceGrace={(settings.AdvancedAudioDetection ? PlaybackSilenceGracePeriod.TotalSeconds : 0):0}s"
                : "unavailable (see preceding audio-device warning for details)"
            : "not checked (Stay unmuted while audio is playing is disabled)";

        AppLog.Info(
            $"Idle decision: idle={idle.TotalSeconds:0.0}s threshold={idleThreshold.TotalSeconds:0.0}s " +
            $"settings[Enabled={settings.Enabled}, IdleMinutes={settings.IdleMinutes}, " +
            $"SkipWhileAudioPlaying={settings.SkipWhileAudioPlaying}, AdvancedAudioDetection={settings.AdvancedAudioDetection}, UnmuteOnActivity={settings.UnmuteOnActivity}] " +
            $"mutedByApp={_mutedByUs} deviceMuted={deviceMuted} audioMeter=[{audioDetails}] action={decision.Action}.");

        _lastIdleDiagnosticAt = now;
        _lastIdleDiagnosticSignature = signature;
    }
}
