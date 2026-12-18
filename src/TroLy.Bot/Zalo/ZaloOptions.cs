using System;

namespace TroLy.Bot.Zalo;

public sealed class ZaloOptions
{
    public const string SectionName = "Zalo";

    public string BotToken { get; set; } = "";
    public string OwnerChatId { get; set; } = "";
}
