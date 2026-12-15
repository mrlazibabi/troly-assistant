# Buổi 1: C# cơ bản qua "sổ ghi chú"

Khoảng 1,5 giờ. Đánh dấu `[x]` khi xong mỗi bước để biết mình đang ở đâu.

**Mục tiêu:** viết phần lõi ghi chú trong project `TroLy.Core`, rồi điều khiển nó bằng một app console. Ở buổi 4, bot Zalo sẽ dùng lại đúng phần lõi này. Lõi không phụ thuộc kênh nào: console và Zalo chỉ là hai cách nói chuyện khác nhau với cùng một bộ não.

**Học được:** class library, tham chiếu giữa các project, `record`, `class`, `List<T>`, LINQ.

---

## - [x] Bước 0: Lưu thay đổi của PLAN.md, rồi tạo nhánh mới

```powershell
git add PLAN.md CLAUDE.md docs
git commit -m "docs: update plan and add session 1 lesson"
git push
git switch -c feat/notes-core
```

- Bạn commit các file tài liệu trên `main` trước, để nhánh mới bắt đầu từ trạng thái sạch.
- **Nhánh (branch)** là một bản làm việc riêng. Bạn thử nghiệm thoải mái mà `main` không bị ảnh hưởng. Xong việc thì gộp vào `main` qua Pull Request.

## - [x] Bước 1: Tạo 2 project mới

```powershell
dotnet new classlib -n TroLy.Core -o src/TroLy.Core
dotnet new console -n TroLy.Cli -o src/TroLy.Cli
dotnet sln add src/TroLy.Core src/TroLy.Cli
dotnet add src/TroLy.Cli reference src/TroLy.Core
```

Sau đó xoá file `src/TroLy.Core/Class1.cs`.

- **classlib** (class library) là thư viện: chứa code nhưng không tự chạy được. Project khác phải tham chiếu tới nó để dùng.
- **reference**: cho `TroLy.Cli` dùng được các class trong `TroLy.Core`. Chiều ngược lại thì không: Core không biết gì về Cli. Đó là điều ta muốn.

## - [ ] Bước 2: Kiểu dữ liệu `Note`

Tạo file `src/TroLy.Core/Notes/Note.cs`:

```csharp
namespace TroLy.Core.Notes;

public record Note(int Id, string Text, DateTimeOffset CreatedAt);
```

- **`record`**: kiểu dành cho dữ liệu. Chỉ một dòng, C# tự tạo constructor, các property chỉ đọc, phép so sánh theo giá trị và `ToString()` dễ đọc. Ghi chú đã tạo thì không bị sửa lén ở chỗ khác.
- **`DateTimeOffset`**: thời điểm kèm múi giờ, đúng quy ước "lưu UTC" trong CLAUDE.md.
- **`namespace ...;`** (file-scoped): cả file thuộc namespace này mà không cần bọc thêm `{ }`.

## - [x] Bước 3: Class `NoteBook`

Tạo file `src/TroLy.Core/Notes/NoteBook.cs`:

```csharp
namespace TroLy.Core.Notes;

public class NoteBook
{
    private readonly List<Note> _notes = new();
    private int _nextId = 1;

    public Note Add(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            throw new ArgumentException("Note text must not be empty.", nameof(text));

        var note = new Note(_nextId++, text.Trim(), DateTimeOffset.UtcNow);
        _notes.Add(note);
        return note;
    }

    public IReadOnlyList<Note> GetAll() => _notes.AsReadOnly();
}
```

- **`private readonly`**: chỉ class này đụng được vào danh sách, và biến không bị gán sang một danh sách khác.
- **`_nextId++`**: dùng giá trị hiện tại rồi mới tăng 1. Ghi chú đầu tiên có Id là 1.
- **`throw`** khi đầu vào rỗng: lõi không tin dữ liệu từ bên ngoài, dù đến từ console hay Zalo.
- **`AsReadOnly()`**: bên ngoài chỉ đọc được. Muốn thêm thì phải đi qua `Add`, nơi đã có kiểm tra.

### - [x] 🧩 Bài tập 1: bạn tự viết trong `NoteBook`

- `public bool Remove(int id)`: xoá theo Id; trả `true` nếu có xoá, `false` nếu không tìm thấy.
  *Gợi ý:* `List<T>.RemoveAll(...)` nhận một lambda và trả về số phần tử đã xoá.
- `public IReadOnlyList<Note> Search(string keyword)`: tìm ghi chú chứa từ khoá, không phân biệt hoa thường.
  *Gợi ý:* LINQ `.Where(n => ...)`, `string.Contains(keyword, StringComparison.OrdinalIgnoreCase)`, cuối cùng gọi `.ToList()`.

## - [x] Bước 4: App console

Thay toàn bộ nội dung `src/TroLy.Cli/Program.cs`:

```csharp
using System.Text;
using TroLy.Core.Notes;

Console.OutputEncoding = Encoding.UTF8;
var notes = new NoteBook();
Console.WriteLine("TroLy CLI. Lệnh: note <nội dung> | ds | thoat");

while (true)
{
    Console.Write("> ");
    var line = Console.ReadLine()?.Trim();
    if (line is null || line == "thoat") break;

    if (line.StartsWith("note "))
    {
        var note = notes.Add(line["note ".Length..]);
        Console.WriteLine($"Đã lưu #{note.Id}");
    }
    else if (line == "ds")
    {
        foreach (var n in notes.GetAll())
            Console.WriteLine($"#{n.Id} {n.Text}");
    }
    else
    {
        Console.WriteLine("Không hiểu lệnh.");
    }
}
```

- **Top-level statements**: file không có `class Program` hay `Main`, C# tự bọc code lại.
- **`?.`**: `ReadLine()` trả về `null` khi hết đầu vào (nhấn Ctrl+Z). `?.` nghĩa là "nếu null thì bỏ qua, đừng gọi `Trim`".
- **`line["note ".Length..]`**: cú pháp range, lấy phần chuỗi từ sau chữ `note ` đến hết.
- **`$"..."`**: chuỗi nội suy, chèn giá trị biến vào giữa chuỗi.

### - [x] 🧩 Bài tập 2: thêm lệnh `xoa <số>` và `tim <từ khoá>`

Gọi tới hai hàm bạn viết ở bài tập 1.
*Gợi ý:* `int.TryParse(..., out var id)` để đổi chữ thành số. Người dùng gõ `xoa abc` thì app báo lỗi, không được crash. Nhớ sửa dòng liệt kê lệnh ở đầu chương trình.

## - [x] Bước 5: Chạy thử

```powershell
dotnet run --project src/TroLy.Cli
```

Thử lần lượt: `note mua sữa` → `note gọi anh Nam` → `ds` → `tim SỮA` → `xoa 1` → `xoa abc` → `ds` → `thoat`.

## - [x] Bước 6: Review rồi commit

1. `dotnet build` không còn cảnh báo (warning).
2. Gửi Claude nội dung `NoteBook.cs` và `Program.cs` để review, **trước khi commit**.
3. Sau khi review xong: commit, push nhánh `feat/notes-core`, mở Pull Request trên GitHub rồi gộp vào `main`. Claude sẽ hướng dẫn từng bước khi tới đây.

---

**Gợi ý cho buổi sau:** tắt app là mất hết ghi chú. Buổi 2 sẽ lưu chúng vào SQLite.
