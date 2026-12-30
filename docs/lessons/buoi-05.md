# Buổi 5: Nhắc việc đúng giờ

Buổi này dài, nên chia làm **2 lần ngồi**:

- **Lần 1: nhắc việc** (khoảng 3 giờ), gồm Phần A (bước 0–5, lưu nhắc việc), Phần B (bước 6–8, hiểu giờ người dùng gõ) và Phần C (bước 9–12, gửi nhắc đúng giờ). Kết thúc bằng PR.
- **Lần 2: phát hành v0.1.0 và công khai repo** (Phần D). Nên làm vào một ngày khác, đầu óc tỉnh táo, vì đây là lúc repo lộ ra cho cả thế giới.

Đánh dấu `[x]` khi xong mỗi bước.

**Mục tiêu:** gõ `/nhac 15:30 gọi mẹ`, đúng 15:30 (giờ Việt Nam) bot tự nhắn `⏰ Nhắc: gọi mẹ`, kể cả khi bạn không nhắn gì trước đó.

**Học được:**
- **Value converter** của EF Core: lưu `DateTimeOffset` thành số để SQLite so sánh và sắp xếp được.
- `ExecuteUpdateAsync`: sửa dữ liệu thẳng trong database, không cần tải về trước.
- Múi giờ: lưu UTC, hiểu và hiển thị theo `Asia/Ho_Chi_Minh`. Dùng `DateOnly`, `TimeOnly`, `TryParseExact`.
- `TimeProvider`: không gọi thẳng `DateTimeOffset.UtcNow`, để buổi 6 test được với "giờ giả".
- `PeriodicTimer`: chạy một việc đều đặn mỗi 30 giây trong `BackgroundService`.
- Hai `BackgroundService` chạy song song trong cùng một app.

**Kiến trúc sau buổi này:**

```
                 ┌─ Worker ─────────(mỗi tin một scope)──► CommandHandler ──► INoteRepository
Zalo ◄─► ZaloBotClient                                         │                 IReminderRepository
                 └─ ReminderWorker ─(30 giây một lần)──────────┼──────────────────────► ▲
                                                               ▼                        │
                                         ReminderTimeParser, VietnamTime     EFReminderRepository (SQLite)
                                                 (TroLy.Core)                (TroLy.Infrastructure)
```

---

# Lần 1: Nhắc việc

## Phần A: Lưu nhắc việc

## - [x] Bước 0: Tạo nhánh

```powershell
cd E:\MyApp\TroLy
git switch main
git pull
git switch -c feat/reminders
git status
```

`git status` sẽ thấy `PLAN.md` và `docs/lessons/buoi-04.md` đã sửa, cùng file `docs/lessons/buoi-05.md` mới. Đây là phần Claude cập nhật (buổi 4 ✅, buổi 5 ⏳). Chúng đi theo sang nhánh mới, cứ để đó, commit cùng tài liệu ở bước 12.

## - [x] Bước 1: `Reminder` và `IReminderRepository` trong Core

Tạo thư mục `src/TroLy.Core/Reminders/`, trong đó có 2 file.

`Reminder.cs`:

```csharp
namespace TroLy.Core.Reminders;

public record Reminder(int Id, string Text, DateTimeOffset DueAt, DateTimeOffset CreatedAt, DateTimeOffset? SentAt);
```

`IReminderRepository.cs`:

```csharp
namespace TroLy.Core.Reminders;

public interface IReminderRepository
{
    Task<Reminder> AddAsync(string text, DateTimeOffset dueAt, CancellationToken ct = default);
    Task<IReadOnlyList<Reminder>> GetPendingAsync(CancellationToken ct = default);
    Task<IReadOnlyList<Reminder>> GetDueAsync(DateTimeOffset now, CancellationToken ct = default);
    Task MarkSentAsync(int id, DateTimeOffset sentAt, CancellationToken ct = default);
    Task<bool> RemoveAsync(int id, CancellationToken ct = default);
}
```

- `DueAt`: lúc cần nhắc. `SentAt`: lúc đã gửi. Có dấu `?` (nullable) vì nhắc chưa gửi thì chưa có giá trị.
- `GetPendingAsync`: các nhắc **chưa gửi**, dùng cho lệnh `/nhac`.
- `GetDueAsync(now)`: các nhắc chưa gửi **đã tới giờ**, tức `DueAt <= now`. `ReminderWorker` dùng hàm này.
- `MarkSentAsync`: gửi xong thì ghi `SentAt`, để không gửi lại lần nữa.
- Không xoá nhắc đã gửi: giữ lại làm lịch sử. Thu thập tối thiểu vẫn đúng, vì đây chính là dữ liệu bạn nhập.

## - [x] Bước 2: Thêm bảng vào `TroLyDbContext`, có value converter

Mở `src/TroLy.Infrastructure/Data/TroLyDbContext.cs`.

**2a.** Thêm `using`:

```csharp
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using TroLy.Core.Reminders;
```

**2b.** Dưới dòng `DbSet<Note>`, thêm:

```csharp
public DbSet<Reminder> Reminders => Set<Reminder>();
```

**2c.** Trong `OnModelCreating`, sau khối `modelBuilder.Entity<Note>(...)`, thêm:

```csharp
modelBuilder.Entity<Reminder>(reminder =>
{
    reminder.HasKey(r => r.Id);
    reminder.Property(r => r.Text).IsRequired().HasMaxLength(2000);
    reminder.Property(r => r.DueAt).HasConversion<DateTimeOffsetToBinaryConverter>();
    reminder.Property(r => r.CreatedAt).HasConversion<DateTimeOffsetToBinaryConverter>();
    reminder.Property(r => r.SentAt).HasConversion<DateTimeOffsetToBinaryConverter>();
    reminder.HasIndex(r => r.DueAt);
});
```

**Vì sao cần converter?** (đây là câu hỏi mở trong PLAN.md từ buổi 2)

SQLite không có kiểu ngày giờ, nên mặc định EF lưu `DateTimeOffset` thành **chữ** (TEXT). Với kiểu đó, EF **từ chối** dịch phép so sánh và sắp xếp sang SQL. Claude đã thử khi không có converter, và ra 2 lỗi sau:

```
NotSupportedException: SQLite does not support expressions of type 'DateTimeOffset' in ORDER BY clauses.
InvalidOperationException: The LINQ expression 'DbSet<Reminder>() ... could not be translated.
```

- Giống lỗi `VietnameseText` ở buổi 2: **build vẫn qua, chạy mới hỏng**.
- `DateTimeOffsetToBinaryConverter` đổi thời gian thành một số `long` (cột INTEGER). Số thì so sánh và sắp xếp được, và thứ tự số trùng với thứ tự thời gian, vì ta luôn lưu UTC.
- `HasIndex(r => r.DueAt)`: tạo chỉ mục (index) để tìm "nhắc đã tới giờ" nhanh, không phải đọc cả bảng.
- **Vì sao không áp dụng cho `Note.CreatedAt`?** Cột đó đã có dữ liệu dạng chữ. Đổi kiểu cột thì phải viết thêm code chuyển dữ liệu cũ sang số, nếu không ghi chú cũ sẽ đọc lỗi. Ghi chú chỉ sắp xếp theo `Id` nên không cần đổi.

## - [x] Bước 3: `EFReminderRepository`

Tạo `src/TroLy.Infrastructure/Reminders/EFReminderRepository.cs`:

```csharp
using Microsoft.EntityFrameworkCore;
using TroLy.Core.Reminders;
using TroLy.Infrastructure.Data;

namespace TroLy.Infrastructure.Reminders;

public class EFReminderRepository(TroLyDbContext db) : IReminderRepository
{
    public async Task<Reminder> AddAsync(string text, DateTimeOffset dueAt, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(text))
            throw new ArgumentException("Reminder text cannot be empty.", nameof(text));

        var trimmedText = text.Trim();
        if (trimmedText.Length > 2000)
            throw new ArgumentException("Reminder text cannot exceed 2000 characters.", nameof(text));

        var reminder = new Reminder(0, trimmedText, dueAt.ToUniversalTime(), DateTimeOffset.UtcNow, null);
        db.Reminders.Add(reminder);
        await db.SaveChangesAsync(ct);
        return reminder;
    }

    public async Task<IReadOnlyList<Reminder>> GetPendingAsync(CancellationToken ct = default)
    {
        return await db.Reminders.AsNoTracking()
            .Where(r => r.SentAt == null)
            .OrderBy(r => r.DueAt)
            .ToListAsync(ct);
    }

    public async Task MarkSentAsync(int id, DateTimeOffset sentAt, CancellationToken ct = default)
    {
        await db.Reminders
            .Where(r => r.Id == id)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.SentAt, sentAt.ToUniversalTime()), ct);
    }

    // Bài tập 1: thay 2 dòng dưới bằng code thật
    public Task<IReadOnlyList<Reminder>> GetDueAsync(DateTimeOffset now, CancellationToken ct = default) => throw new NotImplementedException();
    public Task<bool> RemoveAsync(int id, CancellationToken ct = default) => throw new NotImplementedException();
}
```

- `dueAt.ToUniversalTime()`: lúc nào cũng lưu UTC (theo quy ước trong CLAUDE.md), dù nơi gọi có truyền giờ +07:00.
- **`ExecuteUpdateAsync`**: giống `ExecuteDeleteAsync` ở buổi 2, chạy thẳng một câu `UPDATE ... SET SentAt = ... WHERE Id = ...` trong database. Vì `Reminder` là `record` (không sửa được sau khi tạo), cách này gọn hơn nhiều so với tải về, tạo bản sao rồi lưu lại.

## - [x] Bài tập 1: `GetDueAsync` và `RemoveAsync`

- **`GetDueAsync`**: giống `GetPendingAsync`, nhưng `Where` có thêm điều kiện `r.DueAt <= now`. Hai điều kiện nối bằng `&&`. Vẫn `OrderBy(r => r.DueAt)`, để nhắc nào tới trước thì gửi trước.
- **`RemoveAsync`**: giống `RemoveAsync` của ghi chú (`ExecuteDeleteAsync`, trả `> 0`). Chỉ xoá nhắc **chưa gửi**, tức thêm `&& r.SentAt == null`. Nhắc đã gửi là lịch sử, `/xoanhac` không đụng tới.
- Nhớ đổi `=> throw ...` thành `async ... { ... }`.

`dotnet build` ra 0 lỗi.

## - [x] Bước 4: Tạo migration `AddReminders`

```powershell
dotnet ef migrations add AddReminders --project src/TroLy.Infrastructure --startup-project src/TroLy.Infrastructure
```

Mở file `src/TroLy.Infrastructure/Migrations/<ngày giờ>_AddReminders.cs` ra đọc (**không sửa**), kiểm tra:

- [ ] Có `CreateTable(name: "Reminders", ...)`.
- [ ] `DueAt`, `CreatedAt`, `SentAt` có `type: "INTEGER"`. Nếu là `"TEXT"` thì converter chưa ăn: xoá migration bằng `dotnet ef migrations remove --project src/TroLy.Infrastructure --startup-project src/TroLy.Infrastructure`, xem lại bước 2, rồi tạo lại.
- [ ] Có `CreateIndex(name: "IX_Reminders_DueAt", ...)`.
- [ ] **Không** có dòng nào nhắc tới bảng `Notes`. Ghi chú cũ của bạn không bị đụng tới.

Chưa cần chạy gì: Bot và Cli tự chạy migration khi khởi động.

## - [x] Bước 5: Đăng ký trong `AddInfrastructure()`

Mở `src/TroLy.Infrastructure/DependencyInjection.cs`. Thêm `using TroLy.Core.Reminders;` và `using TroLy.Infrastructure.Reminders;`, rồi thêm dòng sau ngay dưới dòng `AddScoped<INoteRepository, ...>`:

```csharp
services.AddScoped<IReminderRepository, EFReminderRepository>();
```

`dotnet build` ra 0 lỗi, 0 cảnh báo. Hết Phần A, có thể nghỉ một chút.

---

## Phần B: Hiểu giờ người dùng gõ

## - [x] Bước 6: `VietnamTime` trong Core

Tạo `src/TroLy.Core/Time/VietnamTime.cs`:

```csharp
namespace TroLy.Core.Time;

public static class VietnamTime
{
    public static readonly TimeZoneInfo Zone = TimeZoneInfo.FindSystemTimeZoneById("Asia/Ho_Chi_Minh");

    public static string Format(DateTimeOffset time) =>
        TimeZoneInfo.ConvertTime(time, Zone).ToString("HH:mm dd/MM");
}
```

- **Quy tắc vàng:** database chỉ chứa UTC. Chỉ đổi sang giờ Việt Nam ở 2 chỗ: khi **đọc** giờ người dùng gõ, và khi **hiển thị**.
- `"Asia/Ho_Chi_Minh"` là tên múi giờ chuẩn quốc tế (IANA). .NET trên Windows và Linux đều hiểu tên này, nên buổi 12 chạy Docker không phải sửa.
- Việt Nam không đổi giờ theo mùa (luôn là UTC+7), nhưng vẫn dùng `TimeZoneInfo` thay vì viết cứng `+7`. Như vậy code đúng kiểu chuyên nghiệp và đọc là hiểu.
- `HH` là giờ theo kiểu 24 tiếng (15, không phải 3). `MM` viết hoa là tháng, `mm` viết thường là phút. Đừng nhầm hai cái này.

## - [x] Bước 7: `ReminderTimeParser`: đọc `15:30`, `7h30`, `9h`, `30p`

Tạo `src/TroLy.Core/Reminders/ReminderTimeParser.cs`:

```csharp
using System.Globalization;

namespace TroLy.Core.Reminders;

public static class ReminderTimeParser
{
    private const int MaxRelativeMinutes = 7 * 24 * 60; // 1 tuần
    private static readonly string[] TimeFormats = ["H:mm", "H'h'mm", "H'h'"];

    public static bool TryParse(string input, DateTimeOffset now, TimeZoneInfo zone,
        out DateTimeOffset dueAt, out string text)
    {
        dueAt = default;
        text = "";

        var parts = input.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length < 2)
            return false;

        var first = parts[0].ToLowerInvariant();
        var rest = parts[1];

        // "30p": sau 30 phút
        if (first.EndsWith('p') && int.TryParse(first[..^1], out var minutes)
            && minutes > 0 && minutes <= MaxRelativeMinutes)
        {
            dueAt = now.AddMinutes(minutes);
            text = rest;
            return true;
        }

        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, zone).DateTime);

        // "15:30", "7h30", "9h": hôm nay; nếu giờ đó đã qua thì ngày mai
        if (TryParseTime(first, out var time))
        {
            var due = ToUtc(today, time, zone);
            dueAt = due > now ? due : ToUtc(today.AddDays(1), time, zone);
            text = rest;
            return true;
        }

        // Bài tập 2: "25/12 9h sinh nhật"

        return false;
    }

    private static bool TryParseTime(string token, out TimeOnly time) =>
        TimeOnly.TryParseExact(token, TimeFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out time);

    private static DateTimeOffset ToUtc(DateOnly date, TimeOnly time, TimeZoneInfo zone)
    {
        var local = date.ToDateTime(time);
        return new DateTimeOffset(local, zone.GetUtcOffset(local)).ToUniversalTime();
    }
}
```

Giải thích:
- **Kiểu `TryXxx`**: trả `bool` cho biết đọc được hay không. Kết quả trả ra qua tham số `out`, giống `int.TryParse` bạn đã dùng. Hàm này không ném lỗi khi người dùng gõ sai.
- **Vì sao `now` và `zone` là tham số** thay vì gọi thẳng `DateTimeOffset.UtcNow` bên trong? Để hàm là **hàm thuần** (pure function): cùng đầu vào thì luôn ra cùng kết quả. Buổi 6 test sẽ truyền `now = 20:00 ngày 29/12` rồi kiểm tra `15:30` có ra ngày 30/12 không.
- `Split(' ', 2, ...)`: cắt **tối đa 2 phần** tại dấu cách. `15:30 gọi mẹ lúc tối` cho ra `["15:30", "gọi mẹ lúc tối"]`. `RemoveEmptyEntries | TrimEntries` bỏ dấu cách thừa.
- `first[..^1]`: `^1` là "đếm từ cuối lên 1", nên `"30p"[..^1]` là `"30"`.
- **Định dạng giờ:** `H` là giờ 0–23, viết được 1 hoặc 2 chữ số. `'h'` nằm trong dấu nháy đơn là chữ `h` bình thường, không phải ký hiệu định dạng. Vì vậy `"H'h'mm"` đọc được `7h30`, còn `"H'h'"` đọc được `9h`. Trước đó đã `ToLowerInvariant()`, nên `9H` cũng chạy.
- `CultureInfo.InvariantCulture`: đọc theo một chuẩn cố định, không phụ thuộc cài đặt ngôn ngữ của máy.
- **Đã qua thì ngày mai:** đang 20:00 mà gõ `/nhac 15:30 ...` thì hiểu là 15:30 ngày mai. Đây là điều người ta thường muốn nói.
- **`ToUtc`**: ghép ngày và giờ thành "giờ Việt Nam", gắn độ lệch `+07:00` (`GetUtcOffset`), rồi đổi về UTC.

## - [x] Bài tập 2: Đọc `25/12 9h sinh nhật`

Thay dòng `// Bài tập 2` bằng một khối `if` mới. Gợi ý:

- Dùng `DateOnly.TryParseExact(first, "d/M", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)`.
- Đọc được ngày thì `rest` (ví dụ `"9h sinh nhật"`) phải **cắt thêm một lần nữa** giống dòng `parts`. Phần đầu đưa vào `TryParseTime`, phần sau là nội dung. Thiếu giờ hoặc thiếu nội dung thì `return false`.
- Ngày năm nay: `var thisYear = new DateOnly(today.Year, date.Month, date.Day);`. Đã qua thì dùng `thisYear.AddYears(1)`, giống cách làm "đã qua thì ngày mai" ở trên.
- Nhớ gán cả `dueAt` lẫn `text` trước khi `return true`.

Thử trong đầu: hôm nay 29/12, `25/12 9h sinh nhật` phải ra 09:00 ngày 25/12 năm **sau**. Còn `31/12 23:59 giao thừa` phải ra năm **nay**.

## - [x] Bước 8: Lệnh `/nhac` và `/xoanhac` trong `CommandHandler`

Mở `src/TroLy.Core/Commands/CommandHandler.cs`.

**8a.** Thêm `using TroLy.Core.Reminders;` và `using TroLy.Core.Time;`. Đổi constructor:

```csharp
public sealed class CommandHandler(INoteRepository notes, IReminderRepository reminders, TimeProvider clock)
```

`TimeProvider` là class có sẵn của .NET để lấy giờ hiện tại (`clock.GetUtcNow()`). Khi chạy thật thì dùng `TimeProvider.System`, tức giờ của máy. Buổi 6 test sẽ thay bằng "đồng hồ giả" để tua thời gian.

**8b.** Trong `HelpText`, thêm 3 dòng sau dòng `/xoa`:

```
/nhac <giờ> <nội dung>: đặt nhắc việc. Giờ viết kiểu 15:30, 7h30, 30p hoặc 25/12 9h
/nhac: xem các nhắc việc sắp tới
/xoanhac <số>: huỷ nhắc việc
```

Trong `StartText`, sửa phần "Mình lưu những gì" và phần "Lưu ý" thành:

```
- Nội dung ghi chú và nhắc việc bạn gửi, kèm thời điểm tạo và giờ nhắc.
- Dữ liệu nằm trong một file trên máy chạy bot. Tin nhắn đi qua máy chủ của Zalo.

Lưu ý: tin nhắn gửi lúc bot đang tắt sẽ bị mất, bot không nhận được. Nhắc việc đến hạn lúc bot tắt sẽ được gửi khi bot bật lại.
```

**8c.** Trong `switch`, thêm 2 nhánh trước dòng `_ =>`:

```csharp
"/nhac" => argument.Length == 0 ? await ListRemindersAsync(ct) : await AddReminderAsync(argument, ct),
"/xoanhac" => await RemoveReminderAsync(argument, ct),
```

`/nhac` không có gì phía sau thì xem danh sách, có thì đặt nhắc mới.

**8d.** Thêm method đặt nhắc:

```csharp
private async Task<string> AddReminderAsync(string argument, CancellationToken ct)
{
    if (!ReminderTimeParser.TryParse(argument, clock.GetUtcNow(), VietnamTime.Zone, out var dueAt, out var text))
        return "Mình chưa hiểu giờ nhắc. Ví dụ: /nhac 15:30 gọi mẹ, /nhac 30p nấu cơm, /nhac 25/12 9h sinh nhật";

    var reminder = await reminders.AddAsync(text, dueAt, ct);
    return $"Đã đặt nhắc #{reminder.Id} lúc {VietnamTime.Format(reminder.DueAt)}: {reminder.Text}";
}
```

Bot nhắc lại **giờ đã hiểu** (`15:30 30/12`), để nếu hiểu sai ngày thì bạn thấy ngay và `/xoanhac` được.

## - [x] Bài tập 3: `ListRemindersAsync` và `RemoveReminderAsync`

- **`ListRemindersAsync`**: gọi `reminders.GetPendingAsync(ct)`. Rỗng thì trả `"Chưa có nhắc việc nào sắp tới."`. Có thì mỗi nhắc một dòng `#5 15:30 30/12 gọi mẹ`, dùng `VietnamTime.Format(r.DueAt)` và `string.Join("\n", ...)` giống `FormatNotes`.
- **`RemoveReminderAsync`**: giống `RemoveNoteAsync`. Sai số thì trả `"Cách dùng: /xoanhac <số>. Ví dụ: /xoanhac 2"`. Xoá được thì `"Đã huỷ nhắc #2"`, không được thì `"Không có nhắc việc #2 đang chờ"`.

**8e. Sửa chỗ tạo `CommandHandler`:**

- **Bot** (`src/TroLy.Bot/Program.cs`): DI tự lo `IReminderRepository` (đăng ký ở bước 5). Chỉ cần thêm dòng sau ngay trước `AddScoped<CommandHandler>()`:

  ```csharp
  builder.Services.AddSingleton(TimeProvider.System);
  ```

- **Cli** (`src/TroLy.Cli/Program.cs`): Cli tự `new`, nên phải đưa đủ 3 tham số:

  ```csharp
  var commands = new CommandHandler(notes, new EFReminderRepository(db), TimeProvider.System);
  ```

  (thêm `using TroLy.Infrastructure.Reminders;`). Cli đặt và xem được nhắc, nhưng **không gửi** nhắc, vì việc gửi là của bot.

`dotnet build` ra 0 lỗi, 0 cảnh báo.

---

## Phần C: Gửi nhắc đúng giờ

## - [x] Bước 9: `ReminderWorker`

Tạo `src/TroLy.Bot/ReminderWorker.cs`:

```csharp
using Microsoft.Extensions.Options;
using TroLy.Bot.Zalo;
using TroLy.Core.Reminders;

namespace TroLy.Bot;

public sealed class ReminderWorker(
    ZaloBotClient zalo,
    IServiceScopeFactory scopeFactory,
    IOptions<ZaloOptions> options,
    TimeProvider clock,
    ILogger<ReminderWorker> logger) : BackgroundService
{
    private static readonly TimeSpan CheckInterval = TimeSpan.FromSeconds(30);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(CheckInterval, clock);
        try
        {
            do
            {
                try
                {
                    await SendDueRemindersAsync(stoppingToken);
                }
                catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
                {
                    logger.LogError(ex, "Sending reminders failed, retrying on next tick");
                }
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
    }

    private async Task SendDueRemindersAsync(CancellationToken ct)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var reminders = scope.ServiceProvider.GetRequiredService<IReminderRepository>();

        foreach (var reminder in await reminders.GetDueAsync(clock.GetUtcNow(), ct))
        {
            await zalo.SendMessageAsync(options.Value.OwnerChatId, $"⏰ Nhắc: {reminder.Text}", ct);
            await reminders.MarkSentAsync(reminder.Id, clock.GetUtcNow(), ct);
            logger.LogInformation("Sent reminder {ReminderId}", reminder.Id);
        }
    }
}
```

Trong `Program.cs` của Bot, ngay dưới `AddHostedService<Worker>();`, thêm:

```csharp
builder.Services.AddHostedService<ReminderWorker>();
```

Giải thích:
- **Hai `BackgroundService` chạy song song:** `Worker` chờ tin nhắn, `ReminderWorker` xem đồng hồ. Cả hai dùng chung `ZaloBotClient`, nhưng mỗi lần làm việc lại có scope và `DbContext` riêng, nên không giẫm chân nhau.
- **`PeriodicTimer`**: cứ 30 giây "tích" một lần. `do { ... } while` chạy **ngay lần đầu** khi bật bot, rồi mới chờ. Nhờ vậy, nhắc bị lỡ lúc bot tắt được gửi ngay khi bật lại.
- **Nhắc chậm nhất 30 giây:** đặt 15:30 thì tin tới trong khoảng 15:30:00–15:30:30. Như vậy là đủ cho nhắc việc.
- **Gửi trước, ghi `SentAt` sau:** nếu app chết đúng giữa hai việc, lần sau nhắc sẽ bị gửi **lại** (trùng một tin). Làm ngược lại (ghi trước, gửi sau) thì có thể **mất** nhắc. Với nhắc việc, trùng một tin còn hơn là mất.
- **2 lớp `catch`:** lớp trong bắt lỗi của một lượt (Zalo lỗi, mất mạng), ghi log rồi chờ lượt sau. Lớp ngoài bắt việc dừng app (Ctrl+C) để thoát êm. `when (!stoppingToken.IsCancellationRequested)` nghĩa là "chỉ bắt khi không phải đang tắt".
- **Log chỉ ghi id**, không ghi nội dung nhắc (theo CLAUDE.md).
- Mỗi nhắc là 1 tin, **tính vào hạn mức 3.000 tin/tháng**.

`dotnet build` ra 0 lỗi, 0 cảnh báo.

## - [x] Bước 10: Chạy thử từ điện thoại

```powershell
dotnet run --project src/TroLy.Bot
```

Lần chạy đầu sẽ áp dụng migration `AddReminders`. Nhắn lần lượt:

| Gửi | Mong đợi |
|---|---|
| `/ds` | Ghi chú cũ vẫn còn đủ (migration không đụng `Notes`) |
| `/nhac 2p thử nhắc` | `Đã đặt nhắc #1 lúc <giờ hiện tại + 2 phút>: thử nhắc` |
| `/nhac` | Thấy `#1 ... thử nhắc` |
| (đợi 2–3 phút) | Bot tự nhắn `⏰ Nhắc: thử nhắc` |
| `/nhac` | `Chưa có nhắc việc nào sắp tới.` (nhắc đã gửi không còn trong danh sách) |
| `/nhac 7h30 tập thể dục` | Giờ hiển thị là 07:30 **ngày mai** (nếu lúc này đã qua 7:30) |
| `/nhac 25/12 9h sinh nhật` | 09:00 25/12. Kiểm tra bài tập 2 |
| `/nhac abc` | `Mình chưa hiểu giờ nhắc...` |
| `/xoanhac <số của 7h30>` | `Đã huỷ nhắc #...` |
| `/xoanhac 1` | `Không có nhắc việc #1 đang chờ` (đã gửi rồi) |
| `/start` | Có dòng mới về nhắc việc |

**Thử tình huống bot tắt:**
1. Gửi `/nhac 1p bot tắt vẫn nhắc`.
2. Đợi bot trả lời `Đã đặt nhắc...`, rồi bấm Ctrl+C tắt bot ngay. Đợi 2 phút.
3. Chạy lại bot. Trong vòng vài giây phải nhận được `⏰ Nhắc: bot tắt vẫn nhắc`.

## - [x] Bước 11: Kiểm tra log

```powershell
$env:Logging__LogLevel__Default = "Trace"
dotnet run --project src/TroLy.Bot *>&1 | Tee-Object -FilePath "$env:TEMP\troly-bot.log"
```

Gửi `/nhac 1p kiemtranhac7391`. **Đợi tới khi bot nhắn** `⏰ Nhắc: kiemtranhac7391` (chậm nhất khoảng 1,5 phút), rồi **đợi thêm 10 giây** mới Ctrl+C. Ctrl+C dừng luôn cả `Tee-Object`, nên dòng log nào chưa kịp ghi vào file sẽ bị mất. Sau đó:

```powershell
Remove-Item Env:Logging__LogLevel__Default
$s = dotnet user-secrets list --project src/TroLy.Bot --json | Select-Object -Skip 1 | Select-Object -SkipLast 1 | ConvertFrom-Json
$parts = $s.'Zalo:BotToken'.Split(':')
"Token trong log: " + (Select-String -Path "$env:TEMP\troly-bot.log" -SimpleMatch -Pattern $parts -Quiet)
"Nội dung nhắc trong log: " + (Select-String -Path "$env:TEMP\troly-bot.log" -SimpleMatch -Pattern "kiemtranhac7391" -Quiet)
"Log có ghi được không: " + (Select-String -Path "$env:TEMP\troly-bot.log" -SimpleMatch -Pattern "Bot started" -Quiet)
"Có log gửi nhắc: " + (Select-String -Path "$env:TEMP\troly-bot.log" -SimpleMatch -Pattern "Sent reminder" -Quiet)
"Số dòng log: " + (Get-Content "$env:TEMP\troly-bot.log").Count
Remove-Item "$env:TEMP\troly-bot.log"
```

Phải ra **`False`, `False`, `True`, `True`** và một con số lớn hơn 0.

- 2 dòng `True` là **đối chứng** (positive control): chúng chứng minh file log có ghi được, và `ReminderWorker` thật sự đã gửi trong lần chạy này. Nếu thiếu đối chứng thì `False` ở 2 dòng đầu có thể chỉ vì file rỗng, chứ không phải vì log sạch.
- Báo Claude đúng 5 dòng đó, **không dán log**.

## - [x] Bài tập 4 (tuỳ chọn): Báo nhắc bị trễ

Khi bot tắt lâu, nhắc gửi muộn mà không nói gì thì dễ hiểu lầm. Sửa `SendDueRemindersAsync`:

- Tính `var late = clock.GetUtcNow() - reminder.DueAt;` (kiểu `TimeSpan`).
- Nếu `late > TimeSpan.FromMinutes(5)` thì gửi `$"⏰ Nhắc (trễ {(int)late.TotalMinutes} phút): {reminder.Text}"`, còn không thì giữ như cũ.
- Thử lại tình huống bot tắt ở bước 10, lần này đợi khoảng 7 phút.

## - [x] Bước 12: Review rồi commit

1. `dotnet build` ra 0 cảnh báo.
2. Nhờ Claude review: `EFReminderRepository.cs`, `ReminderTimeParser.cs`, `CommandHandler.cs`, `ReminderWorker.cs`, file migration.
3. Claude cập nhật PLAN.md và CLAUDE.md.
4. Commit và push:

```powershell
git status
git diff
git add src
git commit -m "feat: add reminders with Vietnam time parsing and background sender"
git add PLAN.md CLAUDE.md docs
git commit -m "docs: add session 5 lesson, update plan and structure"
git status
git push -u origin feat/reminders
```

Mở PR `feat/reminders` → `main`, merge, rồi `git switch main` và `git pull`.

---

# Lần 2: Phát hành v0.1.0 và công khai repo (Phần D)

Làm vào **một ngày khác**. Khi bắt đầu, nhắn Claude "bắt đầu phần D buổi 5". Claude sẽ soạn chi tiết từng bước, vì một số công cụ (gitleaks) và màn hình cài đặt của GitHub cần kiểm tra lại phiên bản lúc đó. Danh sách việc lấy từ mục "Việc phải xong trước khi công khai repo" trong PLAN.md:

- [ ] D1. `LICENSE` (MIT, tên bạn, năm 2026)
- [ ] D2. `README.md`: giới thiệu, ảnh chụp màn hình, cách cài và cấu hình secret, mục **Dữ liệu và quyền riêng tư**, câu "không liên kết với Zalo hay VNG". Claude soạn nháp, bạn sửa theo giọng của mình.
- [ ] D3. `SECURITY.md`: cách báo lỗ hổng, phải làm gì khi lộ token
- [ ] D4. Quét **toàn bộ lịch sử Git** tìm secret bằng gitleaks. Nhớ lần lộ phần đầu token ở buổi 3: tin đó chỉ nằm trong chat, không nằm trong Git, nhưng vẫn phải quét để chắc chắn.
- [ ] D5. Cân nhắc **reset token Zalo** trước khi công khai, cho yên tâm (sau đó `dotnet user-secrets set` lại trong terminal của bạn).
- [ ] D6. Quyết định tên repo: giữ `ZL_Assistant` hay đổi sang tên trung tính (ví dụ `troly`)
- [ ] D7. Gắn tag `v0.1.0` và tạo GitHub Release
- [ ] D8. Chuyển repo sang Public. Bật secret scanning, push protection, Dependabot alerts và private vulnerability reporting

---

**Ghi chú:**
- Buổi 6: việc định kỳ, giấy tờ hết hạn, **unit test** với xUnit (`ReminderTimeParser` và `CommandHandler` là hai thứ test đầu tiên, nhờ `now` là tham số và có `TimeProvider`), và GitHub Actions.
