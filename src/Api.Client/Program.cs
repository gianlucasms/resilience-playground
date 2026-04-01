using Api.Client;
using Polly.CircuitBreaker;
using Polly.RateLimiting;
using Polly.Timeout;

var builder = WebApplication.CreateBuilder(args);

var unstableServiceUrl = builder.Configuration["UnstableService:BaseUrl"] ?? "http://localhost:5001";

builder.Services.AddSingleton<ResilienceModeState>();
builder.Services.AddUnstableServiceClients(unstableServiceUrl);

var app = builder.Build();

app.MapGet("/data", async (
    IHttpClientFactory factory,
    ResilienceModeState modeState,
    ILogger<Program> logger) =>
{
    var mode   = modeState.Current;
    var client = factory.CreateClient(mode.ToClientName());

    logger.LogInformation("Calling UnstableService | Mode: {Mode}", mode);

    try
    {
        var response = await client.GetAsync("/unstable-data");

        if (!response.IsSuccessStatusCode)
        {
            logger.LogWarning("Upstream error {StatusCode} | Mode: {Mode}", (int)response.StatusCode, mode);
            return Results.Ok(FallbackResponse.Create(mode, $"Upstream returned {(int)response.StatusCode}"));
        }

        var data = await response.Content.ReadFromJsonAsync<UpstreamResponse>();
        logger.LogInformation("Success | Mode: {Mode}", mode);

        return Results.Ok(new { mode = mode.ToString(), data, fallback = false });
    }
    catch (BrokenCircuitException ex)
    {
        logger.LogError("Circuit is OPEN - request blocked | {Message}", ex.Message);
        return Results.Ok(FallbackResponse.Create(mode, "Circuit breaker open"));
    }
    catch (RateLimiterRejectedException)
    {
        logger.LogError("Rate limit exceeded | Mode: {Mode}", mode);
        return Results.Ok(FallbackResponse.Create(mode, "Rate limit exceeded"));
    }
    catch (TimeoutRejectedException)
    {
        logger.LogError("Request timed out | Mode: {Mode}", mode);
        return Results.Ok(FallbackResponse.Create(mode, "Request timed out"));
    }
    catch (Exception ex)
    {
        logger.LogError("Unhandled failure | Mode: {Mode} | {Message}", mode, ex.Message);
        return Results.Ok(FallbackResponse.Create(mode, ex.Message));
    }
});

app.MapGet("/mode/no-resilience", (ResilienceModeState state) =>
{
    state.Switch(ResilienceMode.NoResilience);
    return Results.Ok(new { active = nameof(ResilienceMode.NoResilience) });
});

app.MapGet("/mode/retry-only", (ResilienceModeState state) =>
{
    state.Switch(ResilienceMode.RetryOnly);
    return Results.Ok(new { active = nameof(ResilienceMode.RetryOnly) });
});

app.MapGet("/mode/full-resilience", (ResilienceModeState state) =>
{
    state.Switch(ResilienceMode.FullResilience);
    return Results.Ok(new { active = nameof(ResilienceMode.FullResilience) });
});

app.MapGet("/mode", (ResilienceModeState state) =>
    Results.Ok(new { current = state.Current.ToString() }));

app.Run();

record UpstreamResponse(bool Success, string Message, DateTime Timestamp);
