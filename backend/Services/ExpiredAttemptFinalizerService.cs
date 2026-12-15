namespace ExamSphere.Api.Services;

/// <summary>
/// Periodically finalizes overdue InProgress exam attempts so abandoned attempts
/// are evaluated even if the student closes the browser or disconnects.
/// </summary>
public class ExpiredAttemptFinalizerService : BackgroundService
{
    private static readonly TimeSpan SweepInterval = TimeSpan.FromSeconds(30);
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<ExpiredAttemptFinalizerService> _logger;

    public ExpiredAttemptFinalizerService(
        IServiceScopeFactory scopeFactory,
        ILogger<ExpiredAttemptFinalizerService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    public async Task<int> RunSweepOnceAsync(CancellationToken cancellationToken = default)
    {
        using var scope = _scopeFactory.CreateScope();
        var attemptService = scope.ServiceProvider.GetRequiredService<IAttemptService>();
        var finalizedCount = await attemptService.FinalizeExpiredAttemptsAsync(cancellationToken);
        if (finalizedCount > 0)
        {
            _logger.LogInformation("Auto-finalized {Count} overdue exam attempt(s).", finalizedCount);
        }

        return finalizedCount;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await RunSweepOnceAsync(stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                _logger.LogWarning(ex, "Skipping overdue attempt sweep (database may not be ready).");
            }

            try
            {
                await Task.Delay(SweepInterval, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }
}
