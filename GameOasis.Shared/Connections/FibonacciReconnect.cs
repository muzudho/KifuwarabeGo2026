namespace GameOasis.Shared.Connections;

/// <summary>One reconnect sequence. The first attempt after day 30 is the final attempt.</summary>
public sealed class FibonacciReconnect(TimeProvider? timeProvider = null)
{
    private static readonly TimeSpan FinalAttemptThreshold = TimeSpan.FromDays(30);
    private readonly TimeProvider _time = timeProvider ?? TimeProvider.System;
    private readonly long _started = (timeProvider ?? TimeProvider.System).GetTimestamp();
    private int _minutes = 1;
    private int _followingMinutes = 1;

    public int Attempts { get; private set; }
    public bool LastAttemptWasFinal { get; private set; }

    public TimeSpan NextDelay(double randomFraction)
    {
        if (!(randomFraction >= 0 && randomFraction <= 1))
            throw new ArgumentOutOfRangeException(nameof(randomFraction));
        if (LastAttemptWasFinal) throw new InvalidOperationException("The final reconnect attempt has already run.");

        var delay = TimeSpan.FromMinutes(_minutes * (1 + 0.10 * randomFraction));
        (_minutes, _followingMinutes) = (_followingMinutes, _minutes + _followingMinutes);
        Attempts++;
        return delay;
    }

    public void MarkAttempt() => LastAttemptWasFinal = IsFinalAttempt(_time.GetElapsedTime(_started));

    public static bool IsFinalAttempt(TimeSpan elapsed) => elapsed > FinalAttemptThreshold;
}
