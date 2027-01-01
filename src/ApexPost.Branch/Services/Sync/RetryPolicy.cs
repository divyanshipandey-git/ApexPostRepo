namespace ApexPost.Branch.Services.Sync;

/// <summary>How long to wait between two tries of the same entry, and when to stop trying. See DECISIONS-W10.md (D5).</summary>
public static class RetryPolicy
{
    public const int MaxAttempts = 10;

    public static readonly TimeSpan MaxDelay = TimeSpan.FromMinutes(5);

    /// <summary>The wait after the given number of failed attempts: 2, 4, 8, 16 ... seconds, never more than 5 minutes.</summary>
    public static TimeSpan DelayAfter(int failedAttempts)
    {
        if (failedAttempts < 1)
        {
            return TimeSpan.Zero;
        }

        var seconds = Math.Pow(2, Math.Min(failedAttempts, 20));
        return TimeSpan.FromSeconds(Math.Min(seconds, MaxDelay.TotalSeconds));
    }
}
