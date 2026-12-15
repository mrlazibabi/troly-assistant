using System.Text;
using TroLy.Core.Notes;

Console.OutputEncoding = Encoding.UTF8;
Console.InputEncoding = Encoding.UTF8;
var notes = new NoteBook();
Console.WriteLine("TroLy Cli. Lệnh: note <nội dung> | ds | tim <từ khoá> | xoa <số> | thoat");

while (true)
{
    Console.Write("> ");
    var line = Console.ReadLine()?.Trim();
    if (line is null || line == "thoat")
        break;
    if (line.StartsWith("note "))
    {
        var note = notes.Add(line["note ".Length..]);
        Console.WriteLine($"Đã lưu #{note.Id}");
    }
    else if (line == "ds")
    {
        foreach (var note in notes.GetAll())
        {
            Console.WriteLine($"#{note.Id} {note.Text}");
        }
    }
    else if (line.StartsWith("tim "))
    {
        var keyword = line["tim".Length..].Trim();
        var results = notes.Search(keyword);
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
            if (notes.Remove(id))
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
