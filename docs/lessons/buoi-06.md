# Buổi 6: Unit test, GitHub Actions, việc định kỳ và giấy tờ hết hạn

Buổi này chia làm **2 lần ngồi**:

- **Lần 1: unit test và GitHub Actions** (khoảng 2–3 giờ, bước 0–12). Kết thúc bằng PR có dấu ✅ xanh.
- **Lần 2: việc định kỳ và giấy tờ hết hạn**. Hướng dẫn chi tiết sẽ viết khi bắt đầu Lần 2. Lúc đó đã có test, nên mỗi chức năng mới đều kèm test.

Làm test trước vì code nhắc việc hiện có rất hợp để tập test. Thêm nữa, khi Lần 2 sửa parser và `ReminderWorker`, các test sẽ báo ngay nếu bạn làm hỏng chức năng cũ.

Đánh dấu `[x]` khi xong mỗi bước.

**Mục tiêu:** `dotnet test` chạy xanh trên máy, và mỗi lần push hay mở PR, GitHub tự build và chạy test rồi hiện ✅ hoặc ❌.

**Học được:**
- **Unit test** (kiểm thử đơn vị): đoạn code tự động kiểm tra một phần nhỏ của chương trình. Chạy trong vài mili giây, không cần Zalo, không cần database.
- xUnit: `[Fact]` (một trường hợp) và `[Theory]` + `[InlineData]` (cùng một test, nhiều bộ dữ liệu).
- Mẫu **AAA** (Arrange, Act, Assert): chuẩn bị, chạy, kiểm tra.
- **Đồ giả** (test double): class giả thay cho database và đồng hồ thật. Nhờ `TimeProvider` và interface repository từ buổi 4–5, phần này làm được dễ dàng.
- **CI** (Continuous Integration, tích hợp liên tục) bằng GitHub Actions: máy của GitHub tự build và test mỗi khi có code mới.

**Kiến trúc sau buổi này:**

```
tests/TroLy.Core.Tests ──tham chiếu──► src/TroLy.Core
   ├─ ReminderTimeParserTests        (gọi thẳng hàm thuần, truyền "now" cố định)
   ├─ CommandHandlerTests            (dùng đồ giả thay cho SQLite và đồng hồ)
   └─ Fakes/ FixedTimeProvider, FakeNoteRepository, FakeReminderRepository

.github/workflows/ci.yml  ──►  GitHub: restore → build → test  ──►  ✅ / ❌ trên PR
```

Test chỉ tham chiếu `TroLy.Core`, **không** tham chiếu Infrastructure hay Bot. Vì vậy test không cần token, không cần file `.db`, và chạy được trên máy của GitHub.

---

# Lần 1: Unit test và GitHub Actions

## - [x] Bước 0: Tạo nhánh

Gõ trong terminal (Ctrl+`), không gõ vào file đang mở:

```powershell
cd E:\MyApp\TroLy
git switch main
git pull
git switch -c feat/tests-ci
```

## - [x] Bước 1: Tạo project test

```powershell
dotnet new xunit -o tests/TroLy.Core.Tests
dotnet sln TroLy.slnx add tests/TroLy.Core.Tests
dotnet add tests/TroLy.Core.Tests reference src/TroLy.Core
```

- Dòng 1 tạo project test từ mẫu xUnit có sẵn trong .NET SDK.
- Dòng 2 thêm nó vào solution, để `dotnet build` và `dotnet test` ở thư mục gốc chạy luôn project này.
- Dòng 3 cho project test **tham chiếu** `TroLy.Core`, để gọi được `ReminderTimeParser` và `CommandHandler`.

Mở `tests/TroLy.Core.Tests/TroLy.Core.Tests.csproj` và xem. Mẫu tự thêm 4 package:

| Package | Để làm gì | Giấy phép |
|---|---|---|
| `xunit` | Thư viện viết test (`[Fact]`, `Assert`) | Apache 2.0 |
| `xunit.runner.visualstudio` | Cho `dotnet test` tìm và chạy test xUnit | Apache 2.0 |
| `Microsoft.NET.Test.Sdk` | Bộ chạy test chung của .NET | MIT |
| `coverlet.collector` | Đo độ phủ code (code coverage), chưa dùng tới | MIT |

Cả 4 đều là giấy phép mở, dùng được (theo quy tắc trong CLAUDE.md). Dòng `<Using Include="Xunit" />` nghĩa là mọi file trong project tự có `using Xunit;`, không cần gõ.

**Kiểm tra:** `<TargetFramework>` phải là `net10.0`.

## - [x] Bước 2: Chạy test mẫu rồi xoá

```powershell
dotnet test
```

Kết quả mong đợi ở dòng cuối: `Test summary: total: 1, failed: 0, succeeded: 1`. Test mẫu `UnitTest1` không kiểm tra gì cả, chỉ để biết mọi thứ đã nối đúng.

Xoá file mẫu:

```powershell
Remove-Item tests/TroLy.Core.Tests/UnitTest1.cs
```

## - [x] Bước 3: Test đầu tiên: `30p`

Tạo file `tests/TroLy.Core.Tests/ReminderTimeParserTests.cs`:

```csharp
using TroLy.Core.Reminders;
using TroLy.Core.Time;

namespace TroLy.Core.Tests;

public class ReminderTimeParserTests
{
    // Mốc cố định: 8:00 sáng 31/12/2026 giờ Việt Nam
    private static readonly DateTimeOffset Now = Vn(2026, 12, 31, 8, 0);

    private static DateTimeOffset Vn(int year, int month, int day, int hour, int minute) =>
        new(year, month, day, hour, minute, 0, TimeSpan.FromHours(7));

    [Fact]
    public void Minutes_AddsToNow()
    {
        // Arrange: đã có Now ở trên

        // Act
        var ok = ReminderTimeParser.TryParse("30p nấu cơm", Now, VietnamTime.Zone,
            out var dueAt, out var text);

        // Assert
        Assert.True(ok);
        Assert.Equal(Now.AddMinutes(30), dueAt);
        Assert.Equal("nấu cơm", text);
    }
}
```

Chạy `dotnet test`, phải thấy `succeeded: 1`.

**Giải thích:**
- `[Fact]` đánh dấu một hàm là test. Test không cần `Main`, `dotnet test` tự tìm mọi hàm có `[Fact]`.
- **Không dùng giờ thật.** `Now` là mốc cố định, nên test cho cùng một kết quả hôm nay, ngày mai hay năm sau. Đây là lý do buổi 5 thiết kế `TryParse` nhận `now` làm tham số.
- `Vn(...)` tạo thời điểm theo giờ Việt Nam (+7). `Assert.Equal` trên `DateTimeOffset` so sánh **cùng một thời khắc**, nên 15:30 (+7) bằng 08:30 UTC.
- Thứ tự tham số của `Assert.Equal` là **(mong đợi, thực tế)**. Đảo ngược thì vẫn chạy, nhưng khi test hỏng câu báo lỗi sẽ ghi ngược "Expected" và "Actual", rất dễ hiểu nhầm.
- Tên test theo dạng `ĐiềuĐượcTest_KếtQuả`, đọc lên như một câu: "Minutes adds to now".

## - [x] Bước 4: Nhiều giờ khác nhau với `[Theory]`

Thêm vào trong class `ReminderTimeParserTests`, bên dưới test `Minutes_AddsToNow`:

```csharp
    [Theory]
    [InlineData("15:30 gọi mẹ", 2026, 12, 31, 15, 30)]        // chưa tới: hôm nay
    [InlineData("9H họp", 2026, 12, 31, 9, 0)]                // chữ hoa vẫn hiểu
    [InlineData("7h30 tập thể dục", 2027, 1, 1, 7, 30)]       // đã qua: ngày mai
    [InlineData("1/1 9h khai trương", 2027, 1, 1, 9, 0)]      // 1/1 năm nay đã qua: năm sau
    [InlineData("25/12 9h sinh nhật", 2027, 12, 25, 9, 0)]
    public void ValidTime_ReturnsExpectedDueAt(string input,
        int year, int month, int day, int hour, int minute)
    {
        var ok = ReminderTimeParser.TryParse(input, Now, VietnamTime.Zone, out var dueAt, out _);

        Assert.True(ok);
        Assert.Equal(Vn(year, month, day, hour, minute), dueAt);
    }
```

Chạy `dotnet test`, phải thấy `succeeded: 6` (1 + 5 dòng `InlineData`).

**Giải thích:**
- `[Theory]` là một test chạy nhiều lần, mỗi dòng `[InlineData]` một lần, mỗi lần được tính là một test riêng.
- Vì sao truyền 5 số mà không truyền thẳng `DateTimeOffset`? Vì tham số của attribute trong C# chỉ nhận **hằng số** (số, chuỗi, `bool`...). `DateTimeOffset` không phải hằng, nên ta truyền các số rồi ghép lại bằng `Vn(...)`.
- `out _` nghĩa là "bỏ qua giá trị này", vì test này không kiểm tra `text`.
- Mỗi dòng chọn để thử **một quy tắc**: hôm nay, ngày mai, năm sau, chữ hoa. Đó là những chỗ dễ sai nhất.

## - [x] Bước 5: Đầu vào sai phải trả `false`

Thêm tiếp vào class:

```csharp
    [Theory]
    [InlineData("")]
    [InlineData("gọi mẹ")]              // không có giờ
    [InlineData("30p")]                 // có giờ, thiếu nội dung
    [InlineData("0p nấu cơm")]          // 0 phút
    [InlineData("99999p nấu cơm")]      // quá 1 tuần
    [InlineData("25/12 sinh nhật")]     // có ngày, thiếu giờ
    [InlineData("31/2 9h sinh nhật")]   // ngày không tồn tại
    public void InvalidInput_ReturnsFalse(string input)
    {
        var ok = ReminderTimeParser.TryParse(input, Now, VietnamTime.Zone, out _, out _);

        Assert.False(ok);
    }
```

Chạy `dotnet test`, phải thấy `succeeded: 13`.

Test cho **đầu vào sai** quan trọng không kém đầu vào đúng: người dùng gõ trên điện thoại, gõ sai là chuyện thường. Parser phải trả `false` (để bot trả lời "Mình chưa hiểu giờ nhắc"), không được ném exception làm bot dừng xử lý tin.

## - [x] Bước 6: Làm test hỏng thử

Một test **chưa bao giờ thấy đỏ** thì chưa chắc nó kiểm tra được gì. Thử phá code một chút:

1. Mở `src/TroLy.Core/Reminders/ReminderTimeParser.cs`, dòng 20:
   ```csharp
   var first = parts[0].ToLowerInvariant();
   ```
   Tạm sửa thành:
   ```csharp
   var first = parts[0];
   ```
2. Chạy `dotnet test`. Phải thấy `failed: 1`, và tên test hỏng có chứa `"9H họp"`. Đọc câu báo lỗi: nó ghi rõ dòng nào và giá trị gì.
3. **Sửa lại như cũ** (thêm lại `.ToLowerInvariant()`), chạy `dotnet test`, phải xanh lại `succeeded: 13`.
4. Chạy `git diff src/` để chắc chắn file parser **không còn thay đổi** nào (không in ra gì là đúng).

Đây chính là giá trị của test: sau này có ai lỡ xoá dòng đó, test báo ngay, khỏi phải đợi bạn gõ `/nhac 9H` trên Zalo mới phát hiện.

## - [x] Bước 7: Đồ giả cho `CommandHandler`

`CommandHandler` cần `INoteRepository`, `IReminderRepository` và `TimeProvider`. Trong test ta **không** dùng SQLite thật. Thay vào đó, ta viết các class giả lưu dữ liệu trong một `List`.

Đây là lợi ích của việc `CommandHandler` phụ thuộc vào **interface** (từ buổi 2 và 4): ở đâu cần, ta thay class khác vào mà không phải sửa một dòng nào của `CommandHandler`.

Tạo thư mục `tests/TroLy.Core.Tests/Fakes/` rồi tạo 3 file.

**`Fakes/FixedTimeProvider.cs`**: đồng hồ luôn chỉ một giờ cố định.

```csharp
namespace TroLy.Core.Tests.Fakes;

internal sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => now;
}
```

`TimeProvider` là class có sẵn của .NET, hàm `GetUtcNow()` là `virtual` nên ta **ghi đè** (`override`) được. Code thật dùng `TimeProvider.System` (giờ thật), test dùng class này.

**`Fakes/FakeNoteRepository.cs`**:

```csharp
using TroLy.Core.Notes;

namespace TroLy.Core.Tests.Fakes;

internal sealed class FakeNoteRepository : INoteRepository
{
    private int _nextId = 1;

    public List<Note> Items { get; } = [];

    public Task<Note> AddAsync(string text, CancellationToken ct = default)
    {
        var note = new Note(_nextId++, text, DateTimeOffset.UnixEpoch);
        Items.Add(note);
        return Task.FromResult(note);
    }

    public Task<IReadOnlyList<Note>> GetAllAsync(CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Note>>(Items);

    public Task<bool> RemoveAsync(int id, CancellationToken ct = default) =>
        Task.FromResult(Items.RemoveAll(n => n.Id == id) > 0);

    public Task<IReadOnlyList<Note>> SearchAsync(string keyword, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Note>>(Items.Where(n => n.Text.Contains(keyword)).ToList());
}
```

**`Fakes/FakeReminderRepository.cs`**:

```csharp
using TroLy.Core.Reminders;

namespace TroLy.Core.Tests.Fakes;

internal sealed class FakeReminderRepository : IReminderRepository
{
    private int _nextId = 1;

    public List<Reminder> Items { get; } = [];

    public Task<Reminder> AddAsync(string text, DateTimeOffset dueAt, CancellationToken ct = default)
    {
        var reminder = new Reminder(_nextId++, text, dueAt, DateTimeOffset.UnixEpoch, null);
        Items.Add(reminder);
        return Task.FromResult(reminder);
    }

    public Task<IReadOnlyList<Reminder>> GetPendingAsync(CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Reminder>>(
            Items.Where(r => r.SentAt == null).OrderBy(r => r.DueAt).ToList());

    public Task<IReadOnlyList<Reminder>> GetDueAsync(DateTimeOffset now, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Reminder>>(
            Items.Where(r => r.SentAt == null && r.DueAt <= now).ToList());

    public Task MarkSentAsync(int id, DateTimeOffset sentAt, CancellationToken ct = default)
    {
        var index = Items.FindIndex(r => r.Id == id);
        if (index >= 0)
            Items[index] = Items[index] with { SentAt = sentAt };
        return Task.CompletedTask;
    }

    public Task<bool> RemoveAsync(int id, CancellationToken ct = default) =>
        Task.FromResult(Items.RemoveAll(r => r.Id == id && r.SentAt == null) > 0);
}
```

**Giải thích:**
- `Task.FromResult(x)` tạo một `Task` đã xong sẵn với kết quả `x`. Interface yêu cầu trả `Task` (vì bản thật đọc database), còn bản giả có kết quả ngay nên không cần `async`.
- `_nextId++` mô phỏng `AUTOINCREMENT`: id không dùng lại kể cả khi xoá, giống bản thật (quy ước trong CLAUDE.md).
- `with { SentAt = sentAt }` tạo **bản sao** của record với một trường đổi giá trị. Record bất biến (immutable), nên không gán thẳng `SentAt` được.
- `internal`: chỉ dùng trong project test, không lộ ra ngoài.
- `Items` để `public` để test xem được bên trong "database giả" có gì.

Chạy `dotnet build` để chắc chắn không lỗi trước khi sang bước sau.

## - [x] Bước 8: Test `CommandHandler`

Tạo file `tests/TroLy.Core.Tests/CommandHandlerTests.cs`:

```csharp
using TroLy.Core.Commands;
using TroLy.Core.Tests.Fakes;

namespace TroLy.Core.Tests;

public class CommandHandlerTests
{
    private readonly FakeNoteRepository _notes = new();
    private readonly FakeReminderRepository _reminders = new();
    private readonly CommandHandler _handler;

    public CommandHandlerTests()
    {
        var now = new DateTimeOffset(2026, 12, 31, 8, 0, 0, TimeSpan.FromHours(7));
        _handler = new CommandHandler(_notes, _reminders, new FixedTimeProvider(now));
    }

    [Theory]
    [InlineData("note mua sữa")]
    [InlineData("Note mua sữa")]           // điện thoại tự viết hoa chữ đầu
    [InlineData("  note   mua sữa  ")]     // dấu cách thừa
    [InlineData("note\nmua sữa")]          // xuống dòng thay cho dấu cách
    public async Task Note_SavesText(string input)
    {
        var reply = await _handler.HandleAsync(input);

        Assert.Equal("Đã lưu #1", reply);
        Assert.Equal("mua sữa", Assert.Single(_notes.Items).Text);
    }

    [Fact]
    public async Task Nhac_SavesReminderInVietnamTime()
    {
        var reply = await _handler.HandleAsync("/nhac 15:30 gọi mẹ");

        Assert.Equal("Đã đặt nhắc #1 lúc 15:30 31/12: gọi mẹ", reply);
        var reminder = Assert.Single(_reminders.Items);
        Assert.Equal(new DateTimeOffset(2026, 12, 31, 8, 30, 0, TimeSpan.Zero), reminder.DueAt);
    }

    [Fact]
    public async Task Ds_NoNotes_SaysEmpty()
    {
        var reply = await _handler.HandleAsync("/DS");

        Assert.Equal("Chưa có ghi chú nào!", reply);
    }

    [Fact]
    public async Task Xoa_NotANumber_SaysInvalid()
    {
        var reply = await _handler.HandleAsync("/xoa abc");

        Assert.StartsWith("Số ghi chú không hợp lệ", reply);
    }

    [Fact]
    public async Task UnknownCommand_ShowsHelp()
    {
        var reply = await _handler.HandleAsync("xin chào");

        Assert.StartsWith("Mình chưa hiểu lệnh này.", reply);
        Assert.Contains("/nhac", reply);
    }
}
```

Chạy `dotnet test`, phải thấy `succeeded: 21` (13 + 8).

**Giải thích:**
- xUnit tạo **một đối tượng `CommandHandlerTests` mới cho mỗi test**, nên mỗi test có "database giả" trống riêng. Vì vậy test nào cũng mong id là `#1`, và các test không ảnh hưởng lẫn nhau.
- Hàm khởi tạo (constructor) đóng vai trò Arrange chung cho mọi test trong class.
- Test async khai báo `async Task`, **không** dùng `async void`. Với `async void`, xUnit không biết khi nào test chạy xong, và lỗi bên trong có thể không được báo.
- `Assert.Single(list)` kiểm tra list có **đúng 1 phần tử** và trả về phần tử đó. Gọn hơn kiểm tra `Count == 1` rồi lấy `[0]`.
- Test `/nhac` kiểm tra cả 2 phía: câu trả lời hiển thị **giờ Việt Nam** (15:30) và dữ liệu lưu là **UTC** (08:30). Đây là quy ước thời gian trong CLAUDE.md, giờ đã có test giữ.
- Với câu trả lời nhiều dòng (help text) chỉ dùng `StartsWith` và `Contains`, không so cả đoạn. Lý do: file trên Windows là CRLF, còn trên máy Linux của GitHub là LF, so cả đoạn sẽ hỏng ở một trong hai nơi.

## - [x] Bước 9: GitHub Actions

Tạo file `.github/workflows/ci.yml` (thư mục `.github` có dấu chấm ở đầu, nằm ngay trong `TroLy`):

```yaml
name: CI

on:
  push:
    branches: [main]
  pull_request:

permissions:
  contents: read

jobs:
  build-test:
    runs-on: ubuntu-latest
    steps:
      - uses: actions/checkout@v7
      - uses: actions/setup-dotnet@v6
        with:
          dotnet-version: 10.0.x
      - run: dotnet restore
      - run: dotnet build --no-restore --configuration Release
      - run: dotnet test --no-build --configuration Release
```

YAML dùng **thụt lề bằng dấu cách** (không dùng Tab) để thể hiện cấp. Sai thụt lề là lỗi thường gặp nhất.

**Giải thích:**
- `on`: chạy khi push lên `main` và khi mở hay cập nhật bất kỳ PR nào. PR của Dependabot cũng được kiểm tra tự động.
- `permissions: contents: read`: workflow chỉ được **đọc** code, không được sửa repo. Nguyên tắc quyền tối thiểu, quan trọng vì repo công khai.
- `runs-on: ubuntu-latest`: chạy trên máy Linux của GitHub, miễn phí với repo công khai. Chạy trên Linux còn kiểm tra luôn được rằng múi giờ `Asia/Ho_Chi_Minh` hoạt động cả ngoài Windows.
- `actions/checkout`: tải code về máy. `actions/setup-dotnet`: cài .NET 10. Hai action này do chính GitHub làm, số `@v7` và `@v6` là bản chính mới nhất.
- `restore`, rồi `build`, rồi `test`. `--no-restore` và `--no-build` để không làm lại bước trước. `Release` là cấu hình build khi phát hành.

**Về bảo mật:**
- Workflow này **không cần secret nào**. Test không gọi Zalo, nên không có token trong CI.
- **Không** bao giờ thêm token Zalo vào GitHub Secrets để "test thật" trong CI.
- Không dùng `pull_request_target`. Kiểu này chạy code của PR từ người lạ với quyền cao hơn.

## - [x] Bước 10: Commit, push, mở PR

```powershell
git status
git diff
```

Đọc kỹ: chỉ có `tests/`, `.github/`, `TroLy.slnx` và file buổi này. **Không** có thay đổi trong `src/` (đã sửa lại ở bước 6).

Gợi ý chia commit:

```powershell
git add TroLy.slnx tests/TroLy.Core.Tests/TroLy.Core.Tests.csproj tests/TroLy.Core.Tests/ReminderTimeParserTests.cs
git commit -m "test: add ReminderTimeParser tests"

git add tests/TroLy.Core.Tests/Fakes tests/TroLy.Core.Tests/CommandHandlerTests.cs
git commit -m "test: add CommandHandler tests with in-memory fakes"

git add .github/workflows/ci.yml
git commit -m "ci: add build and test workflow"

git add docs/lessons/buoi-06.md
git commit -m "docs: add session 6 guide"

git push -u origin feat/tests-ci
```

`ci:` cũng là một loại trong Conventional Commits, dùng cho thay đổi về tích hợp liên tục.

Mở PR trên GitHub. Trong PR, kéo xuống phần checks: phải thấy **CI / build-test** chạy (vòng vàng) rồi ✅ xanh sau khoảng 1–2 phút. Bấm **Details** để xem log từng bước, kéo tới bước `dotnet test`, phải thấy `Passed: 21` (log trên GitHub in kiểu `Passed!  - Failed: 0, Passed: 21`, khác với terminal của bạn).

Nếu ❌: bấm Details, tìm bước đỏ đầu tiên, chụp ảnh gửi mình. Log CI không có secret, nhưng vẫn nên nhìn qua trước khi dán.

## - [x] Bước 11 (tuỳ chọn): Huy hiệu và bảo vệ nhánh

**a) Huy hiệu CI trong README.** Thêm dòng sau ngay dưới tiêu đề `# ...` đầu tiên của `README.md`:

```markdown
[![CI](https://github.com/mrlazibabi/troly-assistant/actions/workflows/ci.yml/badge.svg)](https://github.com/mrlazibabi/troly-assistant/actions/workflows/ci.yml)
```

Người xem CV thấy ngay dự án có test và test đang xanh.

**b) Bảo vệ nhánh `main`.** Trên GitHub: Settings → Branches → Add branch ruleset (hoặc Add rule):
- Target: nhánh `main`.
- Bật **Require status checks to pass**, thêm check `build-test`.
- Bật **Require a pull request before merging** (để trống số người duyệt, vì bạn làm một mình).

Từ đó, PR có test đỏ sẽ không merge được. Bước này làm **sau khi** CI đã chạy ít nhất một lần, vì GitHub chỉ gợi ý tên check đã từng chạy.

## - [x] Bước 12: Review và merge

Báo mình review trước khi merge. Sau khi merge:

```powershell
git switch main
git pull
dotnet test
```

Trên tab **Actions** của repo phải thấy thêm một lần chạy cho `main` (do lệnh merge là một lần push lên `main`), cũng ✅.

## - [ ] Bài tập (tuỳ chọn): Tìm chỗ còn phụ thuộc giờ thật

Viết thử test cho `"29/2 9h sinh nhật"` với `Now` là ngày 31/12/2026.

Câu hỏi: kết quả có phụ thuộc vào **năm thật trên máy** (không phải `Now`) không? Gợi ý: xem `DateOnly.TryParseExact(first, "d/M", ...)` dùng năm nào khi chuỗi không có năm, rồi xem năm 2026 và năm 2028 khác nhau ở đâu.

Chưa cần sửa. Chỉ cần trả lời được và ghi lại, nếu đúng là lỗi thì Lần 2 sẽ sửa cùng parser.

**Kết quả (2026-12-31):** test `LeapDay_UsesYearFromNow` đỏ. Nguyên nhân: chuỗi `"d/M"` không có năm, nên `TryParseExact` lấy **năm thật trên máy** (2026, không nhuận) và `29/2` bị từ chối. Năm 2028 thì parse được, nhưng tiếp theo `new DateOnly(today.Year, 2, 29)` sẽ ném exception nếu `today` rơi vào năm không nhuận. Kết quả phụ thuộc giờ thật, đúng thứ ta muốn tránh.

**Sửa (nhánh `fix/leap-day`):**
1. Kiểm tra ngày/tháng hợp lệ bằng một năm nhuận cố định: `DateOnly.TryParseExact($"{first}/2000", "d/M/yyyy", ...)`. Năm 2000 là năm nhuận, nên mọi ngày có thật (kể cả 29/2) đều qua, còn `31/2` vẫn bị từ chối.
2. Thay đoạn "đã qua thì năm sau" bằng vòng lặp tìm năm gần nhất (tính từ năm của `now`) mà ngày đó tồn tại và chưa qua. Tối đa 8 năm, vì khoảng cách dài nhất giữa hai năm nhuận là 8 năm (2096 → 2104).
3. Đổi tên test thành `LeapDay_PicksNextLeapYear` cho đúng ý. Chạy `dotnet test`, phải ra `succeeded: 22`.

---

# Lần 2: Việc định kỳ và giấy tờ hết hạn

Sẽ viết chi tiết khi bắt đầu Lần 2. Dự kiến:
- Nhắc lặp lại: hằng ngày, hằng tuần, hằng tháng.
- Giấy tờ có ngày hết hạn (bảo hiểm xe, hộ chiếu...), bot báo trước N ngày. Chỉ lưu tên và ngày hết hạn, **không** lưu số giấy tờ (thu thập tối thiểu).
- Mỗi phần có test ngay khi viết.
