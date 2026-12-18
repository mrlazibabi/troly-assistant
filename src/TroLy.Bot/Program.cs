using TroLy.Bot;
using TroLy.Bot.Zalo;

var builder = Host.CreateApplicationBuilder(args);
builder.Services.AddHostedService<Worker>();
builder.Services.AddOptions<ZaloOptions>()
    .Bind(builder.Configuration.GetSection(ZaloOptions.SectionName))
    .Validate(o => !string.IsNullOrWhiteSpace(o.BotToken), "Zalo:BotToken is missing")
    .Validate(o => !string.IsNullOrWhiteSpace(o.OwnerChatId), "Zalo:OwnerChatId is missing")
    .ValidateOnStart();

var host = builder.Build();
host.Run();
