using Microsoft.Extensions.Http.Resilience;
using Polly;
using Polly.RateLimiting;
using System.Threading.RateLimiting;

namespace Api.Client;

internal static class HttpClientExtensions
{
    internal static IServiceCollection AddUnstableServiceClients(
        this IServiceCollection services,
        string baseUrl)
    {
        services.AddSingleton(_ => new ConcurrencyLimiter(new ConcurrencyLimiterOptions
        {
            PermitLimit = 10,
            QueueLimit  = 0
        }));

        services
            .AddHttpClient(ResilienceMode.NoResilience.ToClientName())
            .ConfigureHttpClient(c => c.BaseAddress = new Uri(baseUrl));

        services
            .AddHttpClient(ResilienceMode.RetryOnly.ToClientName())
            .ConfigureHttpClient(c => c.BaseAddress = new Uri(baseUrl))
            .AddResilienceHandler("retry", ConfigureRetryPipeline);

        services
            .AddHttpClient(ResilienceMode.FullResilience.ToClientName())
            .ConfigureHttpClient(c => c.BaseAddress = new Uri(baseUrl))
            .AddResilienceHandler("full", ConfigureFullPipeline);

        return services;
    }

    private static void ConfigureRetryPipeline(
        ResiliencePipelineBuilder<HttpResponseMessage> pipeline,
        ResilienceHandlerContext context)
    {
        var logger = context.ServiceProvider
            .GetRequiredService<ILoggerFactory>()
            .CreateLogger("Resilience");

        pipeline.AddRetry(RetryOptions(logger));
    }

    private static void ConfigureFullPipeline(
        ResiliencePipelineBuilder<HttpResponseMessage> pipeline,
        ResilienceHandlerContext context)
    {
        var logger = context.ServiceProvider
            .GetRequiredService<ILoggerFactory>()
            .CreateLogger("Resilience");

        var rateLimiter = context.ServiceProvider.GetRequiredService<ConcurrencyLimiter>();

        pipeline
            .AddRateLimiter(new RateLimiterStrategyOptions
            {
                RateLimiter = args => rateLimiter.AcquireAsync(1, args.Context.CancellationToken),
                OnRejected  = _ =>
                {
                    logger.LogWarning("Rate limit exceeded - request rejected");
                    return ValueTask.CompletedTask;
                }
            })
            .AddTimeout(TimeSpan.FromSeconds(30))
            .AddRetry(RetryOptions(logger))
            .AddCircuitBreaker(CircuitBreakerOptions(logger))
            .AddTimeout(TimeSpan.FromSeconds(5));
    }

    private static HttpRetryStrategyOptions RetryOptions(ILogger logger) => new()
    {
        MaxRetryAttempts = 3,
        BackoffType      = DelayBackoffType.Exponential,
        UseJitter        = true,
        Delay            = TimeSpan.FromMilliseconds(500),
        OnRetry = args =>
        {
            logger.LogWarning(
                "Retry {Attempt}/{Max} | Delay: {Delay:N0}ms | Reason: {Reason}",
                args.AttemptNumber + 1,
                3,
                args.RetryDelay.TotalMilliseconds,
                args.Outcome.Exception?.Message ?? args.Outcome.Result?.StatusCode.ToString());
            return ValueTask.CompletedTask;
        }
    };

    private static HttpCircuitBreakerStrategyOptions CircuitBreakerOptions(ILogger logger) => new()
    {
        SamplingDuration   = TimeSpan.FromSeconds(10),
        MinimumThroughput  = 5,
        FailureRatio       = 0.5,
        BreakDuration      = TimeSpan.FromSeconds(15),
        OnOpened = args =>
        {
            logger.LogError(
                "Circuit OPENED | Break: {Duration}s | Reason: {Reason}",
                args.BreakDuration.TotalSeconds,
                args.Outcome.Exception?.Message ?? args.Outcome.Result?.StatusCode.ToString());
            return ValueTask.CompletedTask;
        },
        OnClosed = _ =>
        {
            logger.LogInformation("Circuit CLOSED - normal operations resumed");
            return ValueTask.CompletedTask;
        },
        OnHalfOpened = _ =>
        {
            logger.LogInformation("Circuit HALF-OPEN - probing with single request");
            return ValueTask.CompletedTask;
        }
    };
}
