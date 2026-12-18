using System.Text;
using Microsoft.EntityFrameworkCore;
using TroLy.Core.Notes;
using TroLy.Infrastructure.Notes;
using TroLy.Infrastructure.Data;

Console.OutputEncoding = Encoding.UTF8;
Console.InputEncoding = Encoding.UTF8;

await using var db = new TroLyDbContextFactory().CreateDbContext([]);
await db.Database.MigrateAsync();
INoteRepository notes = new EFNoteRepository(db);

Console.WriteLine("TroLy Cli. Lệnh: note <nội dung> | ds | tim <từ khoá> | xoa <số> | thoat");

while (true)
{
    Console.Write("> ");
    var line = Console.ReadLine()?.Trim();
    if (line is null || line == "thoat")
        break;
    if (line.StartsWith("note "))
    {
        try
        {
            var note = await notes.AddAsync(line["note ".Length..]);
            Console.WriteLine($"Đã lưu #{note.Id}");
        }
        catch (ArgumentException ex)
        {
            Console.WriteLine($"Không lưu được: {ex.Message}");
        }

    }
    else if (line == "ds")
    {
        foreach (var note in await notes.GetAllAsync())
        {
            Console.WriteLine($"#{note.Id} {note.Text}");
        }
    }
    else if (line.StartsWith("tim "))
    {
        var keyword = line["tim".Length..].Trim();
        var results = await notes.SearchAsync(keyword);
        if (results.Count == 0)
        {
            Console.WriteLine("Không tìm thấy ghi chú nào!");
        }
        else
        {
            foreach (var note in results)
            {
                Console.WriteLine($"#{note.Id} {note.Text}");
            }
        }
    }
    else if (line.StartsWith("xoa "))
    {
        var idStr = line["xoa".Length..].Trim();
        if (int.TryParse(idStr, out int id))
        {
            if (await notes.RemoveAsync(id))
            {
                Console.WriteLine($"Đã xóa ghi chú #{id}");
            }
            else
            {
                Console.WriteLine($"Không tìm thấy ghi chú #{id}");
            }
        }
        else
        {
            Console.WriteLine("ID không hợp lệ!");
        }
    }
    else
    {
        Console.WriteLine("Lệnh không hợp lệ!");
    }


}
