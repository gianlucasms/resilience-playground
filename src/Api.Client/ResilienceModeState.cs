namespace Api.Client;

public enum ResilienceMode
{
    NoResilience,
    RetryOnly,
    FullResilience
}

public sealed class ResilienceModeState
{
    private ResilienceMode _current = ResilienceMode.FullResilience;

    public ResilienceMode Current => _current;

    public void Switch(ResilienceMode mode) => _current = mode;
}

public static class ResilienceModeExtensions
{
    public static string ToClientName(this ResilienceMode mode) => mode switch
    {
        ResilienceMode.NoResilience   => "client-no-resilience",
        ResilienceMode.RetryOnly      => "client-retry-only",
        ResilienceMode.FullResilience => "client-full-resilience",
        _                             => throw new ArgumentOutOfRangeException(nameof(mode))
    };
}
