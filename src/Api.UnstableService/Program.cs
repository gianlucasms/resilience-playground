var builder = WebApplication.CreateBuilder(args);

var app = builder.Build();

var random = new Random();

app.MapGet("/unstable-data", async (ILogger<Program> logger) =>
{
    var scenario = random.Next(10);
    var requestId = Guid.NewGuid().ToString("N")[..8];

    logger.LogInformation("[{RequestId}] Request received | Scenario: {Scenario}", requestId, ScenarioName(scenario));

    return scenario switch
    {
        < 3 => await SimulateError(requestId, logger),
        < 5 => await SimulateSlow(requestId, logger, random.Next(6_000, 10_000)),
        _   => await SimulateSuccess(requestId, logger, random.Next(100, 2_000))
    };
});

app.Run();

static async Task<IResult> SimulateError(string requestId, ILogger logger)
{
    await Task.Delay(50);
    logger.LogError("[{RequestId}] Returning 500", requestId);
    return Results.Json(
        new UnstableResponse(false, "Simulated server error", DateTime.UtcNow),
        statusCode: 500);
}

static async Task<IResult> SimulateSlow(string requestId, ILogger logger, int delayMs)
{
    logger.LogWarning("[{RequestId}] Slow response | Delay: {Delay}ms", requestId, delayMs);
    await Task.Delay(delayMs);
    return Results.Ok(new UnstableResponse(true, "Slow response", DateTime.UtcNow));
}

static async Task<IResult> SimulateSuccess(string requestId, ILogger logger, int delayMs)
{
    await Task.Delay(delayMs);
    logger.LogInformation("[{RequestId}] Success | Delay: {Delay}ms", requestId, delayMs);
    return Results.Ok(new UnstableResponse(true, "Data retrieved successfully", DateTime.UtcNow));
}

static string ScenarioName(int scenario) => scenario switch
{
    < 3 => "ERROR (500)",
    < 5 => "SLOW (6-10s)",
    _   => "SUCCESS (100-2000ms)"
};

record UnstableResponse(bool Success, string Message, DateTime Timestamp);
