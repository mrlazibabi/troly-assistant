using TroLy.Bot;
using TroLy.Bot.Zalo;

var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddOptions<ZaloOptions>()
    .Bind(builder.Configuration.GetSection(ZaloOptions.SectionName))
    .Validate(o => !string.IsNullOrWhiteSpace(o.BotToken), "Zalo:BotToken is missing")
    .Validate(o => !string.IsNullOrWhiteSpace(o.OwnerChatId), "Zalo:OwnerChatId is missing")
    .ValidateOnStart();
    
builder.Services.AddHttpClient<ZaloBotClient>(client =>
{
    client.BaseAddress = new Uri("https://bot-api.zaloplatforms.com/");
    client.Timeout = TimeSpan.FromSeconds(45);
})
.RemoveAllLoggers()
.UseSocketsHttpHandler((handler,_) => handler.PooledConnectionLifetime = TimeSpan.FromMinutes(5))
.SetHandlerLifetime(Timeout.InfiniteTimeSpan);

builder.Services.AddHostedService<Worker>();

var host = builder.Build();
host.Run();
