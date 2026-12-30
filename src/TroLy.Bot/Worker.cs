using Microsoft.Extensions.Options;
using TroLy.Bot.Zalo;
using TroLy.Core.Commands;

namespace TroLy.Bot;

public sealed class Worker(
    ZaloBotClient zalo,
    IServiceScopeFactory scopeFactory,
    IOptions<ZaloOptions> options,
    ILogger<Worker> logger) : BackgroundService
{
    private const int PollTimeoutSeconds = 30;
    private const int MaxMessageLength = 2000;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("Bot started, waiting for messages");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var update = await zalo.GetUpdateAsync(PollTimeoutSeconds, stoppingToken);
                if (update?.Message is null)
                    continue;

                if (update.Message.Chat.Id != options.Value.OwnerChatId)
                {
                    logger.LogWarning("Ignored a message from a non-owner chat");
                    continue;
                }

                await HandleAsync(update, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Polling failed, retrying in 5 seconds");
                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
            }
        }
    }

    private async Task HandleAsync(ZaloUpdate update, CancellationToken ct)
    {
        logger.LogInformation("Received {EventName}", update.EventName);
        var message = update.Message!;

        string reply;
        if (message.Text is null)
        {
            reply = "Mình mới hiểu tin nhắn chữ thôi.";
        }
        else
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var commands = scope.ServiceProvider.GetRequiredService<CommandHandler>();
            reply = await commands.HandleAsync(message.Text, ct);
        }

        reply = reply.ReplaceLineEndings("\n");

        const string ellipsis = "...";

        if (reply.Length > MaxMessageLength)
        {
            reply = reply[..(MaxMessageLength - ellipsis.Length)] + ellipsis;
        }

        await zalo.SendMessageAsync(message.Chat.Id, reply, ct);
    }
}