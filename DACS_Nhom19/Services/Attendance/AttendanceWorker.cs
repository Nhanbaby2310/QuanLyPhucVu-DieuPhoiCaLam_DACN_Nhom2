using DACS_Nhom19.Options;
using Microsoft.Extensions.Options;

namespace DACS_Nhom19.Services.Attendance;

public sealed class AttendanceWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<AttendanceWorker> _logger;
    private readonly AttendanceOptions _options;

    public AttendanceWorker(
        IServiceScopeFactory scopeFactory,
        ILogger<AttendanceWorker> logger,
        IOptions<AttendanceOptions> options)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
        _options = options.Value;
    }

    protected override async Task ExecuteAsync(
        CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var scope =
                    _scopeFactory.CreateAsyncScope();

                var service = scope.ServiceProvider
                    .GetRequiredService<AttendanceService>();

                await service.ReconcileAsync();
            }
            catch (OperationCanceledException)
                when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                _logger.LogError(
                    exception,
                    "Không thể đối soát chấm công.");
            }

            try
            {
                await Task.Delay(
                    TimeSpan.FromSeconds(
                        _options.ReconcileIntervalSeconds),
                    stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }
}