namespace HushLittlePC;

/// <summary>
/// Prevents a brief zero reading from the endpoint audio meter from being treated as
/// the end of playback. The caller supplies the current sample time for deterministic tests.
/// </summary>
sealed class PlaybackSilenceGuard(TimeSpan silenceGracePeriod)
{
    DateTimeOffset? _silenceStartedAt;

    public bool IsPlaying(bool meterReportsPlaying, DateTimeOffset now)
    {
        if (meterReportsPlaying)
        {
            _silenceStartedAt = null;
            return true;
        }

        _silenceStartedAt ??= now;
        return now - _silenceStartedAt.Value < silenceGracePeriod;
    }

    public void Reset() => _silenceStartedAt = null;
}
