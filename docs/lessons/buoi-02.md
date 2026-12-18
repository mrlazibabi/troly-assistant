# Buổi 2: Lưu ghi chú vào SQLite bằng EF Core

Khoảng 2,5 giờ. Có thể chia làm 2 lần: **Phần A** (bước 0–4) và **Phần B** (bước 5–9). Đánh dấu `[x]` khi xong mỗi bước.

**Mục tiêu:** tắt app rồi bật lại, ghi chú vẫn còn.

**Học được:**
- `interface` và nguyên lý đảo phụ thuộc (dependency inversion)
- `async`/`await`, `Task`, `CancellationToken`
- EF Core: `DbContext`, `DbSet`, migration
- Tách project hạ tầng (Infrastructure) ra khỏi lõi (Core)

**Kiến trúc sau buổi này:**

```
TroLy.Cli ──► TroLy.Infrastructure ──► TroLy.Core
              (EF Core, SQLite)        (Note, INoteRepository, VietnameseText)
```

Core chỉ **khai báo** "cần một nơi lưu ghi chú" bằng `INoteRepository`. Infrastructure **làm thật** việc đó bằng SQLite. Core không biết SQLite tồn tại, nên đúng quy tắc "lõi không đụng IO" trong CLAUDE.md. Sau này muốn đổi sang cơ sở dữ liệu khác, chỉ cần viết lại phần Infrastructure.

---

## Phần A

## - [x] Bước 0: Tạo nhánh mới và dọn 3 điểm còn sót từ buổi 1

```powershell
git switch main
git pull
git switch -c feat/sqlite-notes
```

Sửa 3 điểm review còn sót:
1. Tách `public record Note(...)` từ `NoteBook.cs` sang file mới `src/TroLy.Core/Notes/Note.cs`. Đầu file mới có dòng `namespace TroLy.Core.Notes;`.
2. Trong `Program.cs`, đổi `StartsWith("xoa")` thành `StartsWith("xoa ")`.
3. Sửa dòng hướng dẫn lệnh thành `note <nội dung> | ds | tim <từ khoá> | xoa <số> | thoat`.

```powershell
dotnet build
git add .
git commit -m "refactor: move Note to its own file, tidy CLI commands"
```

Đây là commit `refactor:`, tức sửa lại cách viết code mà không đổi chức năng. Tách riêng commit này để người review biết phần nào là dọn dẹp, phần nào là tính năng mới.

## - [x] Bước 1: Tách hàm bỏ dấu ra class dùng chung

Hàm `RemoveVietnameseDiacritics` đang là `private static` trong `NoteBook`. Buổi này repository SQLite cũng cần nó, và buổi 8 sổ quan hệ cũng cần. Vì vậy ta tách nó ra một class riêng.

Tạo file `src/TroLy.Core/Text/VietnameseText.cs`:

```csharp
using System.Globalization;
using System.Text;

namespace TroLy.Core.Text;

public static class VietnameseText
{
    public static string RemoveDiacritics(string input)
    {
        // Cắt toàn bộ thân hàm RemoveVietnameseDiacritics từ NoteBook.cs dán vào đây
    }
}
```

- **`static class`**: class không tạo đối tượng được. Gọi thẳng `VietnameseText.RemoveDiacritics("sữa")`. Hợp với các hàm tiện ích không có dữ liệu riêng.

Sau đó xoá hàm cũ trong `NoteBook.cs`, sửa chỗ gọi thành `VietnameseText.RemoveDiacritics(...)`, và thêm `using TroLy.Core.Text;` ở đầu file. Chạy `dotnet build` để chắc mọi thứ vẫn ổn.

## - [x] Bước 2: Interface `INoteRepository` trong Core

Tạo file `src/TroLy.Core/Notes/INoteRepository.cs`:

```csharp
namespace TroLy.Core.Notes;

public interface INoteRepository
{
    Task<Note> AddAsync(string text, CancellationToken ct = default);
    Task<IReadOnlyList<Note>> GetAllAsync(CancellationToken ct = default);
    Task<bool> RemoveAsync(int id, CancellationToken ct = default);
    Task<IReadOnlyList<Note>> SearchAsync(string keyword, CancellationToken ct = default);
}
```

- **`interface`**: một bản hợp đồng. Nó liệt kê những việc phải làm được, nhưng không nói làm thế nào. Class nào "ký" hợp đồng (`: INoteRepository`) thì phải viết đủ 4 hàm.
- **`Task<Note>`**: kết quả "sẽ có trong tương lai". Đọc ghi file và truy vấn cơ sở dữ liệu tốn thời gian, nên trong lúc chờ, chương trình làm được việc khác thay vì đứng im.
- **Hậu tố `Async`**: quy ước đặt tên cho hàm trả về `Task`.
- **`CancellationToken ct = default`**: cho phép huỷ giữa chừng, ví dụ khi tắt bot. `= default` nghĩa là không truyền cũng được.

## - [x] Bước 3: Project Infrastructure và package EF Core

```powershell
dotnet new classlib -n TroLy.Infrastructure -o src/TroLy.Infrastructure
Remove-Item src/TroLy.Infrastructure/Class1.cs
dotnet sln add src/TroLy.Infrastructure
dotnet add src/TroLy.Infrastructure reference src/TroLy.Core
dotnet add src/TroLy.Cli reference src/TroLy.Infrastructure
dotnet add src/TroLy.Infrastructure package Microsoft.EntityFrameworkCore.Sqlite --version 10.0.16
dotnet add src/TroLy.Infrastructure package Microsoft.EntityFrameworkCore.Design --version 10.0.16
```

⚠️ **Bắt buộc ghi `--version 10.0.16`.** Không ghi thì NuGet lấy bản mới nhất là EF Core 11, mà bản này chỉ chạy trên .NET 11. Dự án mình dùng .NET 10, nên sẽ báo lỗi `NU1202`. Ta ở lại .NET 10 vì đây là bản LTS (hỗ trợ dài hạn, 3 năm); .NET 11 là bản STS, chỉ được hỗ trợ ngắn hạn. Quy tắc: **phiên bản EF Core phải cùng số đầu với .NET** (10 đi với 10).

Gõ cẩn thận chữ hoa: `TroLy.Infrastructure`. Nhớ chuyện `cli` ở buổi 1.

- **EF Core** (Entity Framework Core) là ORM, tức thư viện chuyển qua lại giữa object C# và bảng trong cơ sở dữ liệu. Bạn viết `db.Notes.Add(note)`, EF tự sinh câu lệnh SQL.
- **`.Sqlite`**: phần kết nối với SQLite. SQLite là cơ sở dữ liệu nằm gọn trong một file, không cần cài server.
- **`.Design`**: công cụ để tạo migration, dùng ở bước 6.
- **Giấy phép:** cả hai package dùng MIT, hợp với quy tắc trong CLAUDE.md.

## - [x] Bước 4: `TroLyDbContext` và nơi đặt file dữ liệu

**4a.** Tạo file `src/TroLy.Infrastructure/Data/DbPaths.cs`:

```csharp
namespace TroLy.Infrastructure.Data;

public static class DbPaths
{
    public static string DefaultConnectionString()
    {
        var folder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "TroLy");
        Directory.CreateDirectory(folder);
        return $"Data Source={Path.Combine(folder, "troly.db")}";
    }
}
```

- File dữ liệu nằm ở `%LOCALAPPDATA%\TroLy\troly.db`, **ngoài thư mục code**. Vì vậy không có cách nào lỡ commit dữ liệu cá nhân lên GitHub. `.gitignore` vẫn chặn `*.db`, đó là lớp bảo vệ thứ hai.
- **`Directory.CreateDirectory`**: tạo thư mục nếu chưa có; đã có thì không làm gì.

**4b.** Tạo file `src/TroLy.Infrastructure/Data/TroLyDbContext.cs`:

```csharp
using Microsoft.EntityFrameworkCore;
using TroLy.Core.Notes;

namespace TroLy.Infrastructure.Data;

public class TroLyDbContext(DbContextOptions<TroLyDbContext> options) : DbContext(options)
{
    public DbSet<Note> Notes => Set<Note>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Note>(note =>
        {
            note.HasKey(n => n.Id);
            note.Property(n => n.Text).IsRequired().HasMaxLength(2000);
        });
    }
}
```

- **`DbContext`**: đại diện cho một phiên làm việc với cơ sở dữ liệu.
- **`DbSet<Note>`**: đại diện cho bảng `Notes`.
- **`(DbContextOptions<...> options)` ngay sau tên class**: cú pháp *primary constructor* của C# 12, viết gọn thay cho một hàm khởi tạo đầy đủ.
- **`OnModelCreating`**: nơi mô tả bảng. `HasKey` là khoá chính. `HasMaxLength(2000)` khớp với giới hạn 2.000 ký tự mỗi tin Zalo.

**4c.** Tạo file `src/TroLy.Infrastructure/Data/TroLyDbContextFactory.cs`:

```csharp
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace TroLy.Infrastructure.Data;

public class TroLyDbContextFactory : IDesignTimeDbContextFactory<TroLyDbContext>
{
    public TroLyDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<TroLyDbContext>()
            .UseSqlite(DbPaths.DefaultConnectionString())
            .Options;
        return new TroLyDbContext(options);
    }
}
```

- Công cụ migration (bước 6) dùng class này để biết cách tạo `TroLyDbContext`. App console cũng tạm dùng nó.
- Buổi 3, bot sẽ dùng cách chuẩn hơn là *dependency injection*.

Chạy `dotnet build`. **Hết phần A**, nghỉ được ở đây.

---

## Phần B

## - [x] Bước 5: `EFNoteRepository` (tôi đưa nửa đầu, nửa sau bạn tự viết)

Tạo file `src/TroLy.Infrastructure/Notes/EFNoteRepository.cs`:

```csharp
using Microsoft.EntityFrameworkCore;
using TroLy.Core.Notes;
using TroLy.Core.Text;
using TroLy.Infrastructure.Data;

namespace TroLy.Infrastructure.Notes;

public class EFNoteRepository(TroLyDbContext db) : INoteRepository
{
    public async Task<Note> AddAsync(string text, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(text))
            throw new ArgumentException("Note text must not be empty.", nameof(text));

        var note = new Note(0, text.Trim(), DateTimeOffset.UtcNow);
        db.Notes.Add(note);
        await db.SaveChangesAsync(ct);
        return note;
    }

    public async Task<IReadOnlyList<Note>> GetAllAsync(CancellationToken ct = default) =>
        await db.Notes.AsNoTracking().OrderBy(n => n.Id).ToListAsync(ct);
}
```

- **`Id = 0`**: báo cho EF biết đây là bản ghi mới. SQLite tự cấp Id (1, 2, 3...), và sau `SaveChangesAsync` thì `note.Id` có giá trị thật.
- **`await`**: chờ việc lưu xong rồi mới chạy tiếp, nhưng không chặn cả chương trình trong lúc chờ.
- **`AsNoTracking()`**: chỉ đọc, không cần EF theo dõi để sửa sau. Nhanh hơn.

### - [x] 🧩 Bài tập 1: bạn tự viết 2 hàm còn lại

- **`RemoveAsync(int id, ...)`**: xoá theo Id, trả `true` nếu có xoá.
  *Gợi ý:* `db.Notes.Where(n => n.Id == id).ExecuteDeleteAsync(ct)` trả về số dòng đã xoá. Cách này giống `RemoveAll` bạn dùng ở buổi 1.
- **`SearchAsync(string keyword, ...)`**: tìm không phân biệt hoa thường và dấu.
  *Gợi ý:* SQLite không hiểu hàm `VietnameseText.RemoveDiacritics` của C#, nên không lọc ngay trong câu truy vấn được. Hãy lấy hết về bằng `GetAllAsync(ct)` rồi lọc bằng LINQ trong bộ nhớ, như buổi 1. Với vài nghìn ghi chú cá nhân thì vẫn rất nhanh. Nhớ kiểm tra `keyword` rỗng.

### - [x] 🧩 Bài tập 2: chặn ghi chú dài quá 2.000 ký tự

`HasMaxLength(2000)` **không** được SQLite kiểm tra; SQLite chấp nhận chuỗi dài bao nhiêu cũng được. Thêm kiểm tra trong `AddAsync`: nếu dài hơn 2.000 ký tự thì ném `ArgumentException`.
*Câu hỏi để nghĩ:* nên kiểm tra trước hay sau khi `Trim()`?

## - [x] Bước 6: Tạo migration

```powershell
dotnet ef migrations add InitialCreate --project src/TroLy.Infrastructure --startup-project src/TroLy.Infrastructure
```

- `--project`: project chứa `DbContext`, cũng là nơi đặt file migration.
- `--startup-project`: project công cụ sẽ build và chạy để tạo `DbContext`. Thiếu tham số này, công cụ tìm project ngay trong thư mục hiện tại. Mà `E:\MyApp\TroLy` chỉ có file solution, không có project nào, nên sẽ báo lỗi.

- **Migration** là file C# mô tả "thay đổi cấu trúc cơ sở dữ liệu". Lần này là tạo bảng `Notes`. Mỗi lần sửa model, ta tạo thêm một migration mới, và lịch sử thay đổi được lưu lại giống Git.
- Lệnh tạo thư mục `src/TroLy.Infrastructure/Migrations`. Mở file `..._InitialCreate.cs` ra đọc: bạn sẽ thấy `CreateTable("Notes", ...)`.
- Migration là code, **có commit**.

## - [x] Bước 7: App console dùng SQLite

Trong `src/TroLy.Cli/Program.cs`:

**7a.** Thay phần đầu file (đến dòng `var notes = new NoteBook();`) bằng:

```csharp
using System.Text;
using Microsoft.EntityFrameworkCore;
using TroLy.Core.Notes;
using TroLy.Infrastructure.Data;
using TroLy.Infrastructure.Notes;

Console.OutputEncoding = Encoding.UTF8;
Console.InputEncoding = Encoding.UTF8;

await using var db = new TroLyDbContextFactory().CreateDbContext([]);
await db.Database.MigrateAsync();
INoteRepository notes = new EFNoteRepository(db);
```

- **`await using`**: khi chương trình kết thúc thì tự đóng kết nối tới cơ sở dữ liệu.
- **`MigrateAsync()`**: lần chạy đầu thì tạo file `troly.db` và bảng `Notes`. Những lần sau, nếu không có migration mới thì không làm gì.
- **`INoteRepository notes = ...`**: biến có kiểu là interface. Phần code bên dưới chỉ biết "một nơi lưu ghi chú", không biết đó là SQLite.

### - [x] 🧩 Bài tập 3: sửa vòng lặp lệnh sang async

Đổi các lời gọi `notes.Add(...)`, `notes.GetAll()`, `notes.Remove(...)`, `notes.Search(...)` thành phiên bản `Async`, có `await` phía trước.
*Ví dụ:* `var note = await notes.AddAsync(line["note ".Length..]);`
Sửa xong, `Program.cs` không còn dùng `NoteBook` nữa.

## - [x] Bước 8: Xoá `NoteBook` và chạy thử

`NoteBook.cs` không còn ai dùng. Xoá nó đi; code cũ vẫn nằm trong lịch sử Git nếu cần xem lại.

```powershell
dotnet build
dotnet run --project src/TroLy.Cli
```

Thử: `note mua sữa` → `note gọi mẹ` → `ds` → `thoat`.
**Chạy lại lần nữa** → `ds`. Ghi chú vẫn còn thì thành công 🎉
Thử tiếp: `tim sua` → `xoa 1` → `thoat` → chạy lại → `ds`.

Muốn xem tận mắt file dữ liệu:
```powershell
Get-Item "$env:LOCALAPPDATA\TroLy\troly.db"
```

## - [x] Bước 9: Review rồi commit

1. `dotnet build` không có cảnh báo.
2. Gửi Claude review: `INoteRepository.cs`, `EFNoteRepository.cs`, `Program.cs`.
3. Sau review:

```powershell
git status
git add .
git commit -m "feat: persist notes in SQLite with EF Core"
git push -u origin feat/sqlite-notes
```

Sau đó mở Pull Request, gộp vào `main`, rồi về máy chạy `git switch main` và `git pull`, giống buổi 1.

Khi chạy `git status`, kiểm tra **không** có file `.db` nào. File dữ liệu nằm ở `%LOCALAPPDATA%`, không nằm trong repo.

---

**Ghi chú cho buổi 5:** SQLite lưu `DateTimeOffset` dưới dạng chữ, nên không so sánh hay sắp xếp được ngay trong câu truy vấn. Khi làm nhắc việc theo giờ, ta sẽ cấu hình để lưu dạng số.
