using ExamSphere.Api.Services;

namespace ExamSphere.Api.Services;

/// <summary>
/// Periodically finalizes overdue InProgress exam attempts so abandoned attempts
/// are evaluated even before a student or examiner queries results.
/// </summary>
public class ExpiredAttemptFinalizerService : BackgroundService
{
    private static readonly TimeSpan SweepInterval = TimeSpan.FromMinutes(1);
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<ExpiredAttemptFinalizerService> _logger;

    public ExpiredAttemptFinalizerService(
        IServiceScopeFactory scopeFactory,
        ILogger<ExpiredAttemptFinalizerService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var attemptService = scope.ServiceProvider.GetRequiredService<IAttemptService>();
                var finalizedCount = await attemptService.FinalizeExpiredAttemptsAsync(stoppingToken);
                if (finalizedCount > 0)
                {
                    _logger.LogInformation("Auto-finalized {Count} overdue exam attempt(s).", finalizedCount);
                }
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
