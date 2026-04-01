namespace Api.Client;

internal static class FallbackResponse
{
    internal static object Create(ResilienceMode mode, string reason) => new
    {
        mode = mode.ToString(),
        fallback = true,
        message = "Service temporarily unavailable",
        reason,
        timestamp = DateTime.UtcNow
    };
}
