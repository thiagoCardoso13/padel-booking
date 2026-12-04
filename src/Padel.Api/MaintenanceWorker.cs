using Padel.Application;

namespace Padel.Api;

public sealed class WorkerOptions
{
    public const string Section = "Worker";

    public bool Enabled { get; set; } = true;

    public int IntervalSeconds { get; set; } = 60;
}

/// <summary>Runs <see cref="MaintenanceService"/> on a timer for as long as the app lives.</summary>
public sealed partial class MaintenanceWorker(IServiceScopeFactory scopes, TimeProvider clock, Microsoft.Extensions.Options.IOptions<WorkerOptions> options, ILogger<MaintenanceWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.Enabled)
        {
            return;
        }

        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(Math.Max(1, options.Value.IntervalSeconds)), clock);
        try
        {
            do
            {
                await RunOnceAsync(stoppingToken);
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException)
        {
            // Shutting down.
        }
    }

    /// <summary>One round. A failure is logged and the next round tries again; the worker never dies of it.</summary>
    internal async Task RunOnceAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var report = await scope.ServiceProvider.GetRequiredService<MaintenanceService>().RunAsync(cancellationToken);
            if (report != new MaintenanceReport(0, 0, 0, 0, 0))
            {
                Done(logger, report.MatchesReleased, report.HoldsExpired, report.RemindersQueued, report.MailsSent, report.MailsFailed);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            Failed(logger, ex);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Maintenance: {Released} matches released, {Expired} holds expired, {Reminders} reminders queued, {Sent} mails sent, {Failed} failed")]
    private static partial void Done(ILogger logger, int released, int expired, int reminders, int sent, int failed);

    [LoggerMessage(Level = LogLevel.Error, Message = "Maintenance round failed")]
    private static partial void Failed(ILogger logger, Exception exception);
}
