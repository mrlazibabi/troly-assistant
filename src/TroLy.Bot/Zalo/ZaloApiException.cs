using System;

namespace TroLy.Bot.Zalo;

public class ZaloApiException(int? errorCode, string? description) : Exception($"Zalo API Error: {errorCode} - {description}")
{
    public int? ErrorCode { get; } = errorCode;
}
