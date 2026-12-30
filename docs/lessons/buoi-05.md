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

**Mục tiêu:** repo `troly-assistant` ở chế độ **Public**, có README, LICENSE, SECURITY.md, bản phát hành `v0.1.0`, và đã quét sạch secret trong **toàn bộ** lịch sử Git.

**Vì sao phải cẩn thận:** công khai là **không rút lại được**. Chuyển về Private sau đó cũng vô ích, vì trong vài phút, bot của người khác có thể đã clone repo. Mọi thứ trong lịch sử Git (kể cả commit cũ, email trong commit) đều lộ ra. Vì vậy phải quét **trước** khi bấm Public.

**Các quyết định đã chốt (2026-12-30):**
- Commit từ nay dùng email ẩn danh (noreply) của GitHub. Commit cũ vẫn giữ Gmail.
- Đổi tên repo từ `ZL_Assistant` thành `troly-assistant`.
- LICENSE ghi tên `LeTuanAnh` (tên trong git config).

## - [x] D0. Ẩn email trong các commit từ nay

1. Trên GitHub: ảnh đại diện → **Settings** → **Emails**.
2. Tick **Keep my email addresses private**. Ngay dưới đó GitHub hiện địa chỉ dạng `<số>+mrlazibabi@users.noreply.github.com`. Copy địa chỉ này.
3. Tick **Block command line pushes that expose my email**. Từ nay, nếu lỡ commit bằng Gmail thì GitHub sẽ từ chối push.
4. Trong terminal:

```powershell
git config --global user.email "<địa chỉ noreply vừa copy>"
"Đang dùng noreply: " + ((git config user.email) -like '*@users.noreply.github.com')
```

Phải ra `True`.

- `--global` áp dụng cho mọi repo trên máy. Hợp lý, vì repo nào lên GitHub cũng nên dùng địa chỉ này.
- Commit cũ vẫn ghi Gmail: đó là lựa chọn của bạn, để khỏi phải viết lại lịch sử. Sau này, khi push mà gặp lỗi `GH007: Your push would publish a private email address`, thì báo Claude.
- Khi bạn merge PR trên web, GitHub tự dùng địa chỉ noreply.

## - [x] D1. Tạo nhánh

```powershell
cd E:\MyApp\TroLy
git switch main
git pull
git switch -c chore/release-v0.1.0
git status
```

Sẽ thấy 3 file mới mà Claude đã soạn: `LICENSE`, `README.md`, `SECURITY.md`, cùng `docs/lessons/buoi-05.md` đã sửa.

## - [x] D2. Đọc và sửa README, SECURITY.md, LICENSE

Claude soạn nháp, **bạn là người chịu trách nhiệm** về những gì repo nói ra. Mở từng file và đọc kỹ.

**README.md:**
- [ ] Mọi câu đều **đúng sự thật** với code hiện tại. Không có câu nào kiểu "an toàn tuyệt đối" hay "chính thức".
- [ ] Có câu "Không liên kết... với Zalo hoặc VNG".
- [ ] Mục **Dữ liệu và quyền riêng tư** khớp với những gì bot thật sự lưu.
- [ ] Sửa giọng văn cho giống bạn, nhất là phần "Quá trình học". Nhà tuyển dụng sẽ đọc đoạn này.
- [ ] Đoạn tiếng Anh ngắn ở đầu là để nhà tuyển dụng nước ngoài hiểu nhanh. Muốn bỏ thì cứ bỏ.
- Bấm **Ctrl+Shift+V** trong VS Code để xem README hiển thị thế nào.

**SECURITY.md:** cách báo lỗ hổng riêng tư (dùng tính năng của GitHub, bật ở bước D9) và việc phải làm khi lộ token.

**LICENSE:** văn bản MIT chuẩn, **không sửa** phần nội dung. Chỉ sửa tên nếu muốn, ví dụ viết thành `Lê Tuấn Anh`.

## - [x] D3. Ảnh demo cho README

README cần file `docs/images/demo.png`.

1. Tạo vài ghi chú và nhắc việc **giả** để chụp, ví dụ `note mua sữa`, `/nhac 9h họp nhóm`, `/ds`, `/nhac`. **Không chụp ghi chú thật** của bạn.
2. Chụp màn hình khung chat Zalo bằng **Win + Shift + S**.
3. Dán vào **Paint**. Dùng hình chữ nhật tô kín để che **tên, ảnh đại diện của bạn**, cùng mọi thông tin cá nhân khác. Cắt (Crop) chỉ giữ khung chat.
4. Tạo thư mục `docs/images` và lưu file thành `docs/images/demo.png`.
5. Xem lại README bằng Ctrl+Shift+V: ảnh phải hiện ra.

## - [ ] D4. Commit trên máy (chưa push)

```powershell
git add LICENSE README.md SECURITY.md docs
git status
git commit -m "docs: add README, LICENSE and SECURITY policy for v0.1.0"
"Commit dùng noreply: " + ((git log -1 --format=%ae) -like '*@users.noreply.github.com')
```

Phải ra `True`. **Chưa push**: phải quét secret ở bước D5 trước.

## - [ ] D5. Quét secret trong toàn bộ lịch sử Git ⭐

**5a. Cài gitleaks** (giấy phép MIT):

```powershell
winget install -e --id Gitleaks.Gitleaks
```

**Đóng terminal, mở terminal mới** (để Windows nhận đường dẫn mới), rồi:

```powershell
cd E:\MyApp\TroLy
gitleaks version
gitleaks git --redact -v
```

- `gitleaks git` quét **mọi commit** trong lịch sử, không chỉ các file hiện có. Nó biết nhận dạng hàng trăm loại secret phổ biến (khoá API, mật khẩu, private key...).
- `--redact` che giá trị secret khi in ra, để kết quả quét không tự làm lộ secret.
- Kết quả mong đợi: dòng cuối có `no leaks found`.
- Nếu ra `leaks found: N`: **dừng lại**, đừng push. Báo Claude **chỉ con số N và tên rule** (cột `RuleID`), không dán gì khác.

**5b. Tìm chính token và chat id của bạn** (gitleaks không biết định dạng token Zalo, nên phải tự tìm):

```powershell
$s = dotnet user-secrets list --project src/TroLy.Bot --json | Select-Object -Skip 1 | Select-Object -SkipLast 1 | ConvertFrom-Json
$history = (git log --all -p) -join "`n"
$parts = $s.'Zalo:BotToken'.Split(':')
"Token trong lịch sử Git: " + [bool]($parts | Where-Object { $history.Contains($_) })
"Chat id trong lịch sử Git: " + $history.Contains($s.'Zalo:OwnerChatId')
"Đối chứng: " + $history.Contains("ReminderWorker")
Remove-Variable s, history, parts
```

- `git log --all -p` in **toàn bộ nội dung thay đổi** của mọi commit trên mọi nhánh, gồm cả commit message.
- Phải ra **`False`, `False`, `True`**. Dòng `True` là đối chứng: nó chứng minh `$history` thật sự có nội dung.
- Báo Claude đúng 3 dòng đó.

## - [ ] D6. (Tuỳ chọn) Tạo lại token Zalo

Ở buổi 3, **phần đầu** của token (trước dấu `:`) từng hiện trong một câu báo lỗi mà bạn dán vào chat với Claude. Phần bí mật (sau dấu `:`) chưa bao giờ lộ, và token chưa bao giờ nằm trong Git. Rủi ro thấp, nên bước này **tuỳ bạn**.

Nếu muốn làm cho yên tâm:
1. Vào trang quản lý bot của Zalo, tìm chức năng tạo lại token. Nếu không có thì bỏ qua bước này.
2. Lưu token mới trong terminal của bạn (**không** gửi qua chat):
   ```powershell
   dotnet user-secrets set "Zalo:BotToken" "<token mới>" --project src/TroLy.Bot
   ```
3. Chạy bot, nhắn `/start` để chắc token mới hoạt động.

## - [ ] D7. Push, mở PR, merge

```powershell
git push -u origin chore/release-v0.1.0
```

Mở PR `chore/release-v0.1.0` → `main` (tiêu đề gợi ý: `docs: README, LICENSE, SECURITY for v0.1.0`). Trên trang PR, bấm tab **Files changed** và xem README hiển thị trên GitHub, nhất là ảnh demo. Merge, rồi:

```powershell
git switch main
git pull
git branch -d chore/release-v0.1.0
```

## - [ ] D8. Đổi tên repo thành `troly-assistant`

1. Trên GitHub, mở repo → **Settings** → **General** → ô **Repository name**, sửa thành `troly-assistant` → **Rename**.
2. Cập nhật địa chỉ remote trên máy:

```powershell
git remote set-url origin https://github.com/mrlazibabi/troly-assistant.git
git remote -v
git fetch
```

`git fetch` chạy không lỗi là xong. GitHub tự chuyển hướng link cũ, nhưng đổi luôn cho rõ ràng.

Tên hiển thị của bot trên Zalo ("Bot zlAssistant") cũng có chữ "zl". Nếu muốn, đổi trong trang quản lý bot. Việc này không bắt buộc cho bước công khai.

## - [ ] D9. Gắn tag `v0.1.0` và tạo GitHub Release

**9a. Tag** (trên `main` đã cập nhật):

```powershell
git switch main
git pull
git tag -a v0.1.0 -m "TroLy v0.1.0: notes and reminders over Zalo"
git push origin v0.1.0
```

- **Tag** là một cái nhãn gắn vào một commit, đánh dấu "đây là bản 0.1.0". `-a` tạo annotated tag, có ghi người tạo, ngày và lời nhắn.
- **Semantic Versioning** (`MAJOR.MINOR.PATCH`): `0.x` nghĩa là còn đang phát triển, cách dùng có thể thay đổi. Lên `1.0.0` ở buổi 13.

**9b. Release:** trên GitHub → **Releases** (cột bên phải) → **Draft a new release** → **Choose a tag**: `v0.1.0` → tiêu đề `v0.1.0` → dán nội dung sau (sửa theo ý bạn) → **Publish release**.

```markdown
Bản phát hành đầu tiên của TroLy: trợ lý cá nhân tự host chạy trên Zalo Bot.

## Tính năng
- Ghi chú: `note`, `/ds`, `/tim` (không phân biệt dấu tiếng Việt), `/xoa`
- Nhắc việc theo giờ Việt Nam: `/nhac 15:30 ...`, `/nhac 30p ...`, `/nhac 25/12 9h ...`, `/xoanhac`
- Nhắc đến hạn lúc bot tắt sẽ được gửi khi bot bật lại
- Chỉ phục vụ chủ bot; `/start` cho biết bot lưu những dữ liệu gì

## Giới hạn
- Tin gửi cho bot lúc bot đang tắt sẽ bị mất
- Mới chạy thử trên Windows

Cách cài đặt: xem README.
```

## - [ ] D10. Chuyển sang Public và bật các tính năng bảo mật

**Lần cuối trước khi bấm:** D5 đã ra `no leaks found` và `False`, `False`, `True` chưa? Chưa thì quay lại D5.

**10a. Public:** repo → **Settings** → **General** → kéo xuống cuối, mục **Danger Zone** → **Change repository visibility** → **Change to public**. GitHub bắt gõ tên repo để xác nhận.

**10b. Bật bảo mật:** repo → **Settings** → mục **Security** ở cột bên trái → **Advanced Security** (tên mục có thể hơi khác tuỳ lúc GitHub cập nhật giao diện). Bật (**Enable**):
- [ ] **Private vulnerability reporting**: người khác báo lỗ hổng riêng cho bạn, như đã viết trong SECURITY.md.
- [ ] **Dependabot alerts**: báo khi một package bạn dùng (EF Core...) có lỗ hổng đã biết.
- [ ] **Secret scanning** và **Push protection**: GitHub chặn push nếu phát hiện secret. Đây là lớp bảo vệ thứ hai, sau thói quen `git diff` của bạn.

**10c. Phần About** (biểu tượng bánh răng cạnh chữ **About** ở trang chính của repo):
- Description: `Trợ lý cá nhân tự host chạy trên Zalo Bot, viết bằng .NET 10: ghi chú và nhắc việc`
- Topics: `dotnet`, `csharp`, `efcore`, `sqlite`, `chatbot`, `personal-assistant`, `self-hosted`, `vietnamese`

## - [ ] D11. Kiểm tra từ góc nhìn người ngoài

Mở **cửa sổ ẩn danh** (Ctrl+Shift+N), **không** đăng nhập, vào `https://github.com/mrlazibabi/troly-assistant`:
- [ ] README hiển thị đúng, có ảnh demo, ảnh không lộ tên hay ảnh đại diện.
- [ ] Tab **Security** có nút **Report a vulnerability**.
- [ ] Mục **Releases** có `v0.1.0`.
- [ ] Bấm thử vài file (`appsettings.json`, `PLAN.md`): không có gì bạn không muốn người khác đọc.

Xong thì báo Claude. Claude sẽ đánh dấu buổi 5 ✅ trong PLAN.md và tick danh sách việc trước khi công khai.

---

**Ghi chú:**
- Buổi 6: việc định kỳ, giấy tờ hết hạn, **unit test** với xUnit (`ReminderTimeParser` và `CommandHandler` là hai thứ test đầu tiên, nhờ `now` là tham số và có `TimeProvider`), và GitHub Actions. Từ buổi 6, repo đã công khai: mọi commit đều được người khác nhìn thấy.
