namespace PortableVoicemail.Utils;

using System.Threading.RateLimiting;

public sealed class CustomRateLimiter : IDisposable
{
    private const string AnonymousId = "anonymous";
    private const int AnonymousLimitFactor = 3;

    private readonly TimeSpan _window;
    private readonly int _permitLimit;
    private readonly PartitionedRateLimiter<string> _limiter;

    public CustomRateLimiter(int window, int permitLimit)
    {
        _window = TimeSpan.FromMinutes(window);
        _permitLimit = permitLimit;
        _limiter = PartitionedRateLimiter.Create<string, string>(id => RateLimitPartition.GetSlidingWindowLimiter(id, CreateOptions));
    }

    public bool TryAcquire(string? id)
    {
        var key = NormalizeId(id);

        using var lease = _limiter.AttemptAcquire(key);
        return lease.IsAcquired;
    }

    public void Dispose()
    {
        _limiter.Dispose();
    }
    
    private SlidingWindowRateLimiterOptions CreateOptions(string id)
    {
        var permitLimit = _permitLimit;
        
        if (id == AnonymousId)
        {
            permitLimit *= AnonymousLimitFactor;
        }

        return new SlidingWindowRateLimiterOptions
        {
            PermitLimit = permitLimit,
            Window = _window,
            SegmentsPerWindow = CalculateSegments(_window),
            QueueLimit = 0
        };
    }

    private static string NormalizeId(string? id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return AnonymousId;
        }

        return id.Trim();
    }
    
    private static int CalculateSegments(TimeSpan window)
    {
        var minutes = window.TotalMinutes;

        if (minutes <= 5)
        {
            return (int)(minutes * 2); // 30 seconds
        }

        return (int)minutes; // over 5 minutes, segment every minute
    }
}