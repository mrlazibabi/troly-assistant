using System.Text;
using Microsoft.EntityFrameworkCore;
using TroLy.Core.Notes;
using TroLy.Core.Commands;
using TroLy.Infrastructure.Notes;
using TroLy.Infrastructure.Data;
using TroLy.Infrastructure.Reminders;

Console.OutputEncoding = Encoding.UTF8;
Console.InputEncoding = Encoding.UTF8;

await using var db = new TroLyDbContextFactory().CreateDbContext([]);
await db.Database.MigrateAsync();

INoteRepository notes = new EFNoteRepository(db);

var commands = new CommandHandler(notes, new EFReminderRepository(db), TimeProvider.System);

Console.WriteLine("TroLy Cli. Lệnh: note <nội dung> | /ds | /tim <từ khoá> | /xoa <số ghi chú> | thoat");

while (true)
{
    Console.Write("> ");

    var line = Console.ReadLine()?.Trim();

    if (line is null || line == "thoat")
        break;

    try
    {
        Console.WriteLine(await commands.HandleAsync(line));
    }
    catch (ArgumentException ex)
    {
        Console.WriteLine($"Không xử lý được: {ex.Message}");
    }
}