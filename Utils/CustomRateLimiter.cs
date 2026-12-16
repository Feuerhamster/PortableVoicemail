namespace PortableVoicemail.Utils;

using System.Threading.RateLimiting;

public sealed class CustomRateLimiter : IDisposable
{
    private const string AnonymousId = "anonymous";
    private const int AnonymousLimitFactor = 3;

    private readonly TimeSpan _window;
    private readonly int _permitLimit;
    private readonly PartitionedRateLimiter<string> _limiter;

    public CustomRateLimiter(TimeSpan window, int permitLimit)
    {
        _window = window;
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

    private const int MinSegments = 3;
    private const int MaxSegments = 40;
    private const int SegmentScale = 3;

    private static int CalculateSegments(TimeSpan window)
    {
        var segments = SegmentScale * Math.Sqrt(window.TotalMinutes);
        return (int)Math.Round(Math.Clamp(segments, MinSegments, MaxSegments));
    }
}