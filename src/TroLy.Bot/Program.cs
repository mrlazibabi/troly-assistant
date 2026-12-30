using Microsoft.EntityFrameworkCore;
using TroLy.Bot;
using TroLy.Bot.Zalo;
using TroLy.Core.Commands;
using TroLy.Infrastructure;
using TroLy.Infrastructure.Data;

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

builder.Services.AddInfrastructure();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<CommandHandler>();
builder.Services.AddHostedService<Worker>();
builder.Services.AddHostedService<ReminderWorker>();

var host = builder.Build();
using (var scope = host.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<TroLyDbContext>();
    await db.Database.MigrateAsync();
}

await host.RunAsync();
