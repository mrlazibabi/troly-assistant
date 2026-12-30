using Microsoft.Extensions.Options;
using TroLy.Bot.Zalo;
using TroLy.Core.Reminders;

namespace TroLy.Bot;

public sealed class ReminderWorker(
    ZaloBotClient zalo,
    IServiceScopeFactory scopeFactory,
    IOptions<ZaloOptions> options,
    TimeProvider clock,
    ILogger<ReminderWorker> logger) : BackgroundService
{
    private static readonly TimeSpan CheckInterval = TimeSpan.FromSeconds(30);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(CheckInterval, clock);
        try
        {
            do
            {
                try
                {
                    await SendDueRemindersAsync(stoppingToken);
                }
                catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
                {
                    logger.LogError(ex, "Sending reminders failed, retrying on next tick");
                }
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
    }

    private async Task SendDueRemindersAsync(CancellationToken ct)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var reminders = scope.ServiceProvider.GetRequiredService<IReminderRepository>();

        foreach (var reminder in await reminders.GetDueAsync(clock.GetUtcNow(), ct))
        {
            var late = clock.GetUtcNow() - reminder.DueAt;

            string message;

            if (late > TimeSpan.FromMinutes(5))
            {
                message = $"Nhắc (trễ {(int)late.TotalMinutes} phút): {reminder.Text}";
            }
            else
            {
                message = $"Nhắc: {reminder.Text}";
            }

            await zalo.SendMessageAsync(options.Value.OwnerChatId, message, ct);

            await reminders.MarkSentAsync(reminder.Id, clock.GetUtcNow(), ct);

            logger.LogInformation("Sent reminder {ReminderId}", reminder.Id);
        }
    }
}