# Buổi 4: Ghi chú qua Zalo và lệnh `/start`

Khoảng 2,5 giờ, chia làm 2 phần: **Phần A** (bước 0–3, viết phần xử lý lệnh) và **Phần B** (bước 4–8, nối vào bot và chạy thử). Đánh dấu `[x]` khi xong mỗi bước.

**Mục tiêu:** từ điện thoại gõ `note mua sữa`, `/ds`, `/tim`, `/xoa` thì bot lưu và đọc ghi chú thật trong SQLite. Lệnh `/start` cho biết đây là bot tự động và bot lưu những dữ liệu gì.

**Học được:**
- **Lifetime trong DI** (vòng đời của một service): Singleton, Scoped, Transient. Vì sao `DbContext` không được dùng thẳng trong `BackgroundService`.
- `IServiceScopeFactory`: tạo một scope (phạm vi) riêng cho mỗi tin nhắn.
- **Extension method** (phương thức mở rộng): viết `services.AddInfrastructure()` để gom phần đăng ký service.
- `switch` expression và **raw string literal** (chuỗi nhiều dòng `"""`).
- Tách phần xử lý lệnh ra khỏi kênh Zalo, để sau này đổi kênh (Cli, web) mà không phải viết lại.

**Kiến trúc sau buổi này:**

```
Zalo ◄─► ZaloBotClient ◄─ Worker ──(mỗi tin một scope)──► CommandHandler ──► INoteRepository
         (TroLy.Bot)      (TroLy.Bot)                     (TroLy.Core)           ▲
                                                                                 │
                                                    EFNoteRepository + TroLyDbContext
                                                    (TroLy.Infrastructure, SQLite)
```

`CommandHandler` nằm trong **Core** và chỉ nhận vào chuỗi, trả ra chuỗi. Nó không biết Zalo là gì. Buổi 6 sẽ viết unit test cho nó.

---

## Phần A

## - [x] Bước 0: Tạo nhánh và nối Bot với Infrastructure

```powershell
cd E:\MyApp\TroLy
git switch main
git pull
git switch -c feat/zalo-notes
dotnet add src/TroLy.Bot reference src/TroLy.Infrastructure
dotnet build
```

- Bot tham chiếu Infrastructure. Core được kéo theo tự động, vì Infrastructure đã tham chiếu Core.
- Không cài package mới: EF Core đi theo Infrastructure sang Bot.
- Mở `src/TroLy.Bot/TroLy.Bot.csproj` xem, sẽ có thêm một dòng `<ProjectReference ...>`.

## - [x] Bước 1: `CommandHandler` trong Core

Tạo thư mục và file `src/TroLy.Core/Commands/CommandHandler.cs`:

```csharp
using TroLy.Core.Notes;

namespace TroLy.Core.Commands;

public sealed class CommandHandler(INoteRepository notes)
{
    private const string HelpText =
        """
        Các lệnh:
        note <nội dung>: lưu ghi chú
        /ds: xem danh sách ghi chú
        /tim <từ khoá>: tìm ghi chú
        /xoa <số>: xoá ghi chú
        /start: giới thiệu bot
        """;

    private const string StartText =
        """
        Xin chào! Mình là TroLy, một bot tự động, không phải người thật.

        Mình lưu những gì:
        - Nội dung ghi chú bạn gửi và thời điểm tạo.
        - Dữ liệu nằm trong một file trên máy chạy bot. Tin nhắn đi qua máy chủ của Zalo.

        Lưu ý: tin nhắn gửi lúc bot đang tắt sẽ bị mất, bot không nhận được.
        """;

    public async Task<string> HandleAsync(string text, CancellationToken ct = default)
    {
        var trimmed = text.Trim();
        var separatorIndex = trimmed.IndexOfAny([' ', '\n']);
        var command = (separatorIndex < 0 ? trimmed : trimmed[..separatorIndex]).ToLowerInvariant();
        var argument = separatorIndex < 0 ? "" : trimmed[(separatorIndex + 1)..].Trim();

        return command switch
        {
            "/start" => StartText + "\n\n" + HelpText,
            "note" => await AddNoteAsync(argument, ct),
            "/ds" => await ListNotesAsync(ct),
            "/tim" => await SearchNotesAsync(argument, ct),
            "/xoa" => await RemoveNoteAsync(argument, ct),
            _ => "Mình chưa hiểu lệnh này.\n\n" + HelpText,
        };
    }

    private async Task<string> AddNoteAsync(string argument, CancellationToken ct)
    {
        if (argument.Length == 0)
            return "Bạn chưa nhập nội dung. Ví dụ: note mua sữa";

        var note = await notes.AddAsync(argument, ct);
        return $"Đã lưu #{note.Id}";
    }

    // Bài tập 1 và 2 sẽ thay 3 dòng dưới đây bằng code thật
    private Task<string> ListNotesAsync(CancellationToken ct) => throw new NotImplementedException();
    private Task<string> SearchNotesAsync(string argument, CancellationToken ct) => throw new NotImplementedException();
    private Task<string> RemoveNoteAsync(string argument, CancellationToken ct) => throw new NotImplementedException();

    private static string FormatNotes(IReadOnlyList<Note> list) =>
        string.Join("\n", list.Select(n => $"#{n.Id} {n.Text}"));
}
```

Rồi `dotnet build`. Giải thích:

- **Raw string literal** `"""..."""`: chuỗi nhiều dòng, không cần `\n`. Phần thụt lề bên trái được bỏ đi, tính theo vị trí của dấu `"""` đóng.
- **Tách lệnh và tham số:** tìm dấu cách (hoặc xuống dòng) đầu tiên. Phần trước là lệnh, phần sau là tham số. Ví dụ `note mua sữa` cho ra lệnh `note`, tham số `mua sữa`. Nếu chỉ gõ `note` thì không có dấu cách, tham số là chuỗi rỗng `""`.
- **`ToLowerInvariant()`:** bàn phím điện thoại hay tự viết hoa chữ đầu (`Note mua sữa`). Đổi về chữ thường thì `Note`, `NOTE`, `/DS` đều chạy.
- **`switch` expression:** so `command` với từng giá trị, khớp cái nào thì trả kết quả của nhánh đó. `_` là "mọi trường hợp còn lại".
- **`throw new NotImplementedException()`:** chỗ giữ tạm, để build được trước khi viết code thật. Nếu lỡ gọi tới thì app ném lỗi.
- **Lệnh `note` không có dấu `/`**: vì đây là lệnh dùng nhiều nhất, gõ `/` trên điện thoại hơi mất công.
- **Vì sao không bắt lỗi dài quá 2000 ký tự?** Zalo chỉ cho gửi tin tối đa 2000 ký tự, bỏ đi `note ` thì còn ít hơn, nên không bao giờ vượt. `EFNoteRepository` vẫn kiểm tra lại cho chắc.
- **`/start` nói đúng sự thật:** không viết những câu như "an toàn tuyệt đối" hay "không ai đọc được", vì tin nhắn có đi qua máy chủ Zalo (xem CLAUDE.md).

## - [x] Bài tập 1: `/ds` và `/tim`

Thay 2 dòng `ListNotesAsync` và `SearchNotesAsync` bằng code thật. Gợi ý:

- Xem lại phần `ds` và `tim` trong `src/TroLy.Cli/Program.cs` mà bạn viết ở buổi 2. Logic giống hệt, nhưng **trả về chuỗi** thay vì `Console.WriteLine`.
- Gọi `notes.GetAllAsync(ct)` hoặc `notes.SearchAsync(argument, ct)`, nhớ `await`. Có kết quả thì trả `FormatNotes(...)`.
- Danh sách rỗng thì trả `"Chưa có ghi chú nào."`. Tìm không thấy thì trả `"Không tìm thấy ghi chú nào."`.
- `/tim` mà không có từ khoá thì phải trả lời hướng dẫn, ví dụ `"Bạn chưa nhập từ khoá. Ví dụ: /tim sua"`. Đừng để lỗi văng ra: `SearchAsync` sẽ ném `ArgumentException` nếu từ khoá rỗng.
- Phải đổi `private Task<string> ... => throw ...` thành `private async Task<string> ...(...) { ... }`.

## - [x] Bài tập 2: `/xoa`

Viết `RemoveNoteAsync`. Gợi ý:

- Dùng `int.TryParse(argument, out var id)`. Không phải số thì trả `"Cách dùng: /xoa <số>. Ví dụ: /xoa 3"`.
- `notes.RemoveAsync(id, ct)` trả `true` nếu xoá được. Trả `$"Đã xoá #{id}"` hoặc `$"Không có ghi chú #{id}"`.

Xong thì `dotnet build` ra 0 lỗi và 0 cảnh báo.

## - [x] Bước 2: `AddInfrastructure()` trong Infrastructure

Tạo file `src/TroLy.Infrastructure/DependencyInjection.cs`:

```csharp
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TroLy.Core.Notes;
using TroLy.Infrastructure.Data;
using TroLy.Infrastructure.Notes;

namespace TroLy.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services)
    {
        services.AddDbContext<TroLyDbContext>(options =>
            options.UseSqlite(DbPaths.DefaultConnectionString()));
        services.AddScoped<INoteRepository, EFNoteRepository>();
        return services;
    }
}
```

- **Extension method:** chữ `this` trước tham số đầu tiên cho phép gọi `builder.Services.AddInfrastructure()` như thể đó là method có sẵn của `IServiceCollection`. Bot chỉ cần gọi một dòng và không cần biết bên trong dùng SQLite hay `EFNoteRepository`.
- **`AddDbContext`** đăng ký `TroLyDbContext` với lifetime **Scoped**.
- **`AddScoped<INoteRepository, EFNoteRepository>()`**: ai xin `INoteRepository` thì DI đưa `EFNoteRepository`. Đây là lúc interface ở buổi 2 phát huy tác dụng.

**3 loại lifetime:**

| Lifetime | Tạo mới khi nào | Ví dụ |
|---|---|---|
| Singleton | Một lần duy nhất, dùng chung đến khi tắt app | `Worker`, `IOptions<...>` |
| Scoped | Một lần cho mỗi scope (mỗi tin nhắn, mỗi request web) | `DbContext`, repository |
| Transient | Mỗi lần có ai xin | typed HttpClient như `ZaloBotClient` |

`DbContext` phải là Scoped vì nó **ghi nhớ** các đối tượng đã đọc hay thêm (change tracking) và không an toàn khi nhiều luồng dùng chung. Dùng một `DbContext` mãi trong app chạy 24/7 thì nó phình to dần, dữ liệu cũ dễ bị lẫn.

## - [x] Bước 3: Đăng ký trong `Program.cs` của Bot

Mở `src/TroLy.Bot/Program.cs`.

**3a.** Thêm `using` ở đầu file:

```csharp
using Microsoft.EntityFrameworkCore;
using TroLy.Core.Commands;
using TroLy.Infrastructure;
using TroLy.Infrastructure.Data;
```

**3b.** Ngay **trước** dòng `builder.Services.AddHostedService<Worker>();`, thêm:

```csharp
builder.Services.AddInfrastructure();
builder.Services.AddScoped<CommandHandler>();
```

**3c.** Thay 2 dòng cuối (`var host = ...` và `host.Run();`) bằng:

```csharp
var host = builder.Build();

using (var scope = host.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<TroLyDbContext>();
    await db.Database.MigrateAsync();
}

await host.RunAsync();
```

- Trước khi bot bắt đầu nhận tin: tạo một scope tạm, lấy `DbContext`, chạy migration (giống Cli), rồi bỏ scope đi.
- `CommandHandler` cũng là Scoped, vì nó dùng `INoteRepository` (Scoped).
- `host.Run()` thành `await host.RunAsync()`, vì phía trên đã có `await`.

**3d.** Trong `src/TroLy.Bot/appsettings.json`, thêm một dòng vào `LogLevel` (nhớ dấu phẩy ở dòng trước):

```json
"Microsoft.EntityFrameworkCore": "Warning"
```

EF Core ghi log mọi câu SQL ở mức Information, rất rối. Giá trị tham số (nội dung ghi chú) mặc định đã bị che thành `?`. Dù vậy, không bao giờ bật `EnableSensitiveDataLogging`, vì nó sẽ in nội dung ghi chú ra log.

`dotnet build`, rồi **Ctrl+S** lưu hết các file (hoặc bật File → Auto Save).

---

## Phần B

## - [x] Bước 4: Thí nghiệm: làm sai để thấy lỗi

Bước này để **hiểu vì sao** cần scope. Bạn sẽ cố tình làm sai rồi hoàn tác.

1. Trong `Worker.cs`, thêm tham số `INoteRepository notes` vào constructor:

   ```csharp
   public sealed class Worker(ZaloBotClient zalo, TroLy.Core.Notes.INoteRepository notes, IOptions<ZaloOptions> options, ILogger<Worker> logger)
   ```

2. Chạy `dotnet run --project src/TroLy.Bot`.
3. App dừng ngay với lỗi, trong đó có dòng:
   `Cannot consume scoped service 'TroLy.Core.Notes.INoteRepository' from singleton 'Microsoft.Extensions.Hosting.IHostedService'.`
4. **Hoàn tác**: xoá tham số `notes` vừa thêm.

Giải thích:
- `Worker` là **Singleton**: tạo một lần, sống đến khi tắt app. Nếu nó giữ một repository Scoped, thì repository (và `DbContext` bên trong) cũng sống mãi theo. Lỗi này gọi là **captive dependency** (service bị giam giữ).
- Ở môi trường **Development**, .NET kiểm tra lỗi này ngay khi khởi động (`ValidateScopes`). `dotnet run` dùng Development, theo `Properties/launchSettings.json`. Khi chạy thật (Production) thì .NET **không** kiểm tra nên lỗi bị giấu, vì vậy phải hiểu và tránh từ lúc viết code.

## - [x] Bước 5: `Worker` tạo một scope cho mỗi tin nhắn

Mở `src/TroLy.Bot/Worker.cs`.

**5a.** Thêm `using TroLy.Core.Commands;` ở đầu file. Thêm `IServiceScopeFactory scopeFactory` vào constructor:

```csharp
public sealed class Worker(
    ZaloBotClient zalo,
    IServiceScopeFactory scopeFactory,
    IOptions<ZaloOptions> options,
    ILogger<Worker> logger) : BackgroundService
```

**5b.** Trong `HandleAsync`, thay đoạn tạo `reply` (đoạn `var reply = message.Text is null ? ... : ...;`) bằng:

```csharp
string reply;
if (message.Text is null)
{
    reply = "Mình mới hiểu tin nhắn chữ thôi.";
}
else
{
    await using var scope = scopeFactory.CreateAsyncScope();
    var commands = scope.ServiceProvider.GetRequiredService<CommandHandler>();
    reply = await commands.HandleAsync(message.Text, ct);
}
```

Giữ nguyên phần cắt `ellipsis` và `SendMessageAsync` phía dưới.

- `IServiceScopeFactory` là Singleton, nên `Worker` giữ nó được.
- Mỗi tin nhắn: tạo scope → DI tạo `CommandHandler` mới → `EFNoteRepository` mới → `TroLyDbContext` mới. Xử lý xong, `await using` huỷ scope, và mọi thứ bên trong được dọn sạch.
- `CreateAsyncScope` kèm `await using`: `DbContext` đóng kết nối kiểu async, không chặn luồng.
- Phần cắt tin dài 2000 ký tự vẫn cần: `/ds` với nhiều ghi chú có thể dài hơn 2000.

`dotnet build` ra 0 lỗi, 0 cảnh báo.

## - [x] Bước 6: Chạy thử từ điện thoại

```powershell
dotnet run --project src/TroLy.Bot
```

Nhắn lần lượt từ Zalo:

| Gửi | Bot trả lời |
|---|---|
| `/start` | Lời giới thiệu và danh sách lệnh, xuống dòng đúng |
| `note mua sữa` | `Đã lưu #...` |
| `Note gọi mẹ` (chữ N hoa) | `Đã lưu #...` |
| `note` | `Bạn chưa nhập nội dung...` |
| `/ds` | Mỗi ghi chú một dòng |
| `/tim sua` (không dấu) | Ra `mua sữa` |
| `/tim` | `Bạn chưa nhập từ khoá...` |
| `/xoa abc` | `Cách dùng: /xoa <số>...` |
| `/xoa <số của mua sữa>` | `Đã xoá #...` |
| `hello` | `Mình chưa hiểu lệnh này.` và danh sách lệnh |
| Một sticker | `Mình mới hiểu tin nhắn chữ thôi.` |

Rồi kiểm tra dữ liệu **còn lại sau khi tắt**:
1. Ctrl+C tắt bot, chạy lại, nhắn `/ds`: ghi chú vẫn còn.
2. Ctrl+C, chạy `dotnet run --project src/TroLy.Cli`, gõ `ds`: thấy **cùng** danh sách đó, vì Cli và Bot dùng chung file `troly.db`.

Mỗi câu bot trả lời tính vào hạn mức 3.000 tin mỗi tháng. Bảng trên chỉ khoảng 15 tin.

## - [x] Bước 7: Kiểm tra log không chứa nội dung ghi chú và token

Giống bước 8b của buổi 3, nhưng tìm thêm **nội dung ghi chú**.

```powershell
$env:Logging__LogLevel__Default = "Trace"
dotnet run --project src/TroLy.Bot *>&1 | Tee-Object -FilePath "$env:TEMP\troly-bot.log"
```

Nhắn `note kiemtralog7391` cho bot, đợi bot trả lời, rồi Ctrl+C. Sau đó:

```powershell
Remove-Item Env:Logging__LogLevel__Default
$s = dotnet user-secrets list --project src/TroLy.Bot --json | Select-Object -Skip 1 | Select-Object -SkipLast 1 | ConvertFrom-Json
$parts = $s.'Zalo:BotToken'.Split(':')
"Token trong log: " + (Select-String -Path "$env:TEMP\troly-bot.log" -SimpleMatch -Pattern $parts -Quiet)
"Ghi chú trong log: " + (Select-String -Path "$env:TEMP\troly-bot.log" -SimpleMatch -Pattern "kiemtralog7391" -Quiet)
Remove-Item "$env:TEMP\troly-bot.log"
```

- Phải ra **2 dòng `False`**. Báo Claude đúng 2 dòng đó, **không dán log**.
- Biến môi trường `Logging__LogLevel__Default` chỉ đổi mức `Default`. Dòng `"Microsoft.EntityFrameworkCore": "Warning"` vẫn giữ, nên EF không in SQL. Lần kiểm tra này xác nhận phần `Worker` và `CommandHandler` không tự in nội dung ra log.
- Sau đó gửi `/ds`, tìm số của `kiemtralog7391` rồi `/xoa` nó đi.

## - [x] Bài tập 3 (tuỳ chọn): Cli dùng chung `CommandHandler`

Chứng minh lõi không phụ thuộc kênh: viết lại vòng lặp trong `src/TroLy.Cli/Program.cs` để dùng `CommandHandler`. Gợi ý:

- Tạo `var commands = new CommandHandler(notes);` (Cli không dùng DI, tự `new` là được).
- Trong vòng lặp: gặp `thoat` thì dừng, còn lại thì `Console.WriteLine(await commands.HandleAsync(line));`.
- Toàn bộ khối `if/else` cho `note`, `ds`, `tim`, `xoa` sẽ biến mất, chỉ còn vài dòng. Sửa dòng giới thiệu lệnh, vì giờ lệnh là `/ds`, `/tim`, `/xoa`.

## - [x] Bước 8: Review rồi commit

1. `dotnet build` ra 0 cảnh báo.
2. Nhờ Claude review: `CommandHandler.cs`, `DependencyInjection.cs`, `Program.cs`, `Worker.cs`.
3. Claude cập nhật PLAN.md và CLAUDE.md.
4. Commit và push:

```powershell
git status
git diff
git add .
git commit -m "feat: handle note commands over Zalo with per-message DI scope"
git push -u origin feat/zalo-notes
```

Đọc kỹ `git diff` trước khi commit: `appsettings.json` mục `Zalo` vẫn phải **rỗng**, và không có file `.db` nào. Mở Pull Request, gộp vào `main`, rồi trên máy chạy `git switch main` và `git pull`.

---

**Ghi chú:**
- Buổi 5: nhắc việc (`/nhac`). Bot sẽ **tự** gửi tin theo giờ, không chờ bạn nhắn trước. Sẽ đổi cách lưu `DateTimeOffset` để so sánh thời gian được trong SQL. Cuối buổi phát hành v0.1.0 và chuyển repo sang công khai.
