using System;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace TroLy.Bot.Zalo;

public sealed class ZaloBotClient(HttpClient http, IOptions<ZaloOptions> options)
{
    private const int NoNewEventsErrorCode = 408;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower
    };

    public async Task<ZaloUpdate?> GetUpdateAsync(int timeoutSeconds, CancellationToken ct)
    {
        var response = await PostAsync<ZaloUpdate>("getUpdates", new { timeout = timeoutSeconds.ToString() }, ct);

        if (response.Ok)
        {
            return response.Result;
        }

        if (response.ErrorCode == NoNewEventsErrorCode)
        {
            return null;
        }

        throw new ZaloApiException(response.ErrorCode, response.Description);
    }

    public async Task SendMessageAsync(string chatId, string text, CancellationToken ct)
    {
        var response = await PostAsync<ZaloSentMessage>("sendMessage", new { chat_id = chatId, text }, ct);

        if (response.Ok is false)
        {
            throw new ZaloApiException(response.ErrorCode, response.Description);
        }

    }

    private async Task<ZaloResponse<T>> PostAsync<T>(string method, object body, CancellationToken ct)
    {
        using var httpResponse = await http.PostAsJsonAsync($"./bot{options.Value.BotToken}/{method}", body, Json, ct);
        var response = await httpResponse.Content.ReadFromJsonAsync<ZaloResponse<T>>(Json, ct);

        return response ?? throw new ZaloApiException((int?)httpResponse.StatusCode, "Empty response body");
    }
}
