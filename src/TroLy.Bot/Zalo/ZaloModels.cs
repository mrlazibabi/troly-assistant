using System;

namespace TroLy.Bot.Zalo;

public record ZaloResponse<T>(bool Ok, T? Result, int? ErrorCode, string? Description);
public record ZaloUpdate(string EventName, ZaloMessage? Message);
public record ZaloMessage(string MessageId, long Date, ZaloUser From, ZaloChat Chat, string? Text);
public record ZaloUser(string Id, string? DisplayName, bool IsBot);
public record ZaloChat(string Id, string ChatType);
public record ZaloSentMessage(string MessageId, long Date);
