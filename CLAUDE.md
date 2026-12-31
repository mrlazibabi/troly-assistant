# TroLy: trợ lý cá nhân chạy trên Zalo Bot

Trợ lý cá nhân tự host: ghi chú, nhắc việc, việc định kỳ và giấy tờ hết hạn, âm lịch và ngày giỗ, sổ quan hệ, bản tin buổi sáng. Viết bằng .NET 10, mã nguồn mở (MIT). Kế hoạch, tiến độ và các quyết định nằm trong [PLAN.md](PLAN.md).

## Cách làm việc: người dùng học, Claude hướng dẫn

Chủ dự án là sinh viên Kỹ thuật phần mềm đang học .NET. Dự án dùng cho CV, nên họ phải tự viết và hiểu từng dòng code.

- Mặc định **không viết hộ code ứng dụng**. Chia việc thành bước nhỏ, nói rõ vì sao, đưa đoạn code ngắn để người dùng tự gõ.
- Khi có lỗi: giải thích nguyên nhân trước, gợi ý hướng sửa, để người dùng tự sửa.
- Chỉ viết cả file khi người dùng nói rõ ("viết hộ phần này"). Tài liệu và file cấu hình thì viết khi được nhờ.
- Cuối mỗi buổi: review code (đúng chưa, dễ đọc không, có lỗ hổng bảo mật không) và gợi ý commit message.
- Trả lời bằng tiếng Việt có dấu. Giải thích thuật ngữ khi dùng lần đầu.

### Trình bày hướng dẫn để người dùng không phải kéo lên tìm

- Đầu mỗi buổi: viết toàn bộ hướng dẫn vào `docs/lessons/buoi-NN.md`, mỗi bước có checkbox `- [ ]`. Người dùng mở file này song song với chat. Đồng thời dán hướng dẫn vào chat.
- Khi người dùng báo xong một bước: tick `- [x]` bước đó trong file buổi.
- Mỗi câu trả lời giữa buổi (hỏi lỗi, hỏi khái niệm…) phải **kết thúc** bằng khối sau:

  ```
  ---
  📍 Đang ở: Buổi N, bước X: <tên bước>
  ▶️ Làm tiếp: <dán lại đầy đủ hướng dẫn của bước cần làm tiếp, gồm cả lệnh và code>
  ⏭️ Còn lại: <các bước sau đó, mỗi bước một dòng>
  ```
- Lệnh có chỗ cần điền (`<token>`, `<email>`): ghi rõ ngay cạnh lệnh là phải thay **cả** dấu `<>` và không để dấu cách thừa. Người dùng đã 2 lần giữ lại `<>` hoặc dấu cách (email, token). Lệnh terminal thì nhắc gõ vào terminal (Ctrl+`), không gõ vào file đang mở.
- Nếu không rõ người dùng đang ở bước nào: xem checkbox trong file buổi và `git status`, rồi hỏi lại một câu ngắn.

## Lệnh

```powershell
dotnet build
dotnet run --project src/TroLy.Cli   # app console để thử phần lõi
dotnet run --project src/TroLy.Bot
dotnet test                      # unit test (tests/TroLy.Core.Tests); CI chạy lại trên GitHub

# Tạo migration khi đổi model (tên migration viết PascalCase, ví dụ AddReminders)
dotnet ef migrations add <Tên> --project src/TroLy.Infrastructure --startup-project src/TroLy.Infrastructure
```

App tự chạy migration khi khởi động (`MigrateAsync`). File dữ liệu: `%LOCALAPPDATA%\TroLy\troly.db`, nằm ngoài repo.

Cấu hình bí mật (người dùng tự chạy trong terminal của họ, **không** chạy qua chat với Claude):
`dotnet user-secrets set "<khoá>" <giá trị> --project src/TroLy.Bot`

| Khoá | Dùng cho |
|---|---|
| `Zalo:BotToken` | Gọi Zalo Bot API |
| `Zalo:OwnerChatId` | Bot chỉ phục vụ chủ |
| `Anthropic:ApiKey` | AI, từ buổi 9, tuỳ chọn |

Khi chạy thật thì dùng biến môi trường, ví dụ `Zalo__BotToken`.

## Cấu trúc

Hiện tại:
- `src/TroLy.Core`: thư viện lõi, không đụng IO, không tham chiếu EF Core.
  - `TroLy.Core.Notes`: `Note` (record), `INoteRepository` (AddAsync, GetAllAsync, RemoveAsync, SearchAsync).
  - `TroLy.Core.Text`: `VietnameseText.RemoveDiacritics` (bỏ dấu, dùng chung cho mọi chức năng tìm kiếm).
  - `TroLy.Core.Reminders`: `Reminder` (record: `DueAt`, `CreatedAt`, `SentAt?`), `IReminderRepository` (AddAsync, GetPendingAsync, GetDueAsync, MarkSentAsync, RemoveAsync chỉ xoá nhắc chưa gửi), `ReminderTimeParser.TryParse(input, now, zone, out dueAt, out text)`: hàm thuần, đọc `30p`, `15:30`/`7h30`/`9h` (đã qua thì ngày mai), `25/12 9h` (đã qua thì năm sau).
  - `TroLy.Core.Time`: `VietnamTime.Zone` (`Asia/Ho_Chi_Minh`), `VietnamTime.Format` (`HH:mm dd/MM`).
  - `TroLy.Core.Commands`: `CommandHandler(notes, reminders, TimeProvider)`, `HandleAsync(text)` nhận chuỗi, trả chuỗi trả lời; không biết gì về Zalo. Lệnh: `note <nội dung>` (không có `/`, không phân biệt hoa thường), `/ds`, `/tim`, `/xoa <id>`, `/nhac <giờ> <nội dung>`, `/nhac` (xem), `/xoanhac <id>`, `/start`; lệnh lạ thì trả danh sách lệnh. Mọi kênh (Bot, Cli) dùng chung class này.
- `src/TroLy.Infrastructure`: phần IO, tham chiếu Core. EF Core + SQLite.
  - `DependencyInjection.AddInfrastructure()`: đăng ký `TroLyDbContext` và các repository (Scoped).
  - `Data`: `TroLyDbContext`, `TroLyDbContextFactory` (cho `dotnet ef` và Cli), `DbPaths`.
  - `Notes`: `EFNoteRepository` (giới hạn 2000 ký tự; tìm kiếm lọc trong bộ nhớ).
  - `Reminders`: `EFReminderRepository` (lưu UTC; `MarkSentAsync` dùng `ExecuteUpdateAsync`). Các cột thời gian của `Reminder` dùng `DateTimeOffsetToBinaryConverter` (INTEGER) để so sánh và sắp xếp được trong SQL; `Notes.CreatedAt` vẫn là TEXT.
  - `Migrations`: do `dotnet ef` sinh ra, có commit, không sửa tay. Hiện có `InitialCreate`, `AddReminders`.
- `src/TroLy.Cli`: app console, tự `new` `EFNoteRepository`, `EFReminderRepository` và `CommandHandler` (không dùng DI), lệnh giống bot cộng thêm `thoat`. Đặt và xem được nhắc nhưng không gửi nhắc. Dùng để thử lõi.
- `src/TroLy.Bot`: Worker Service, bot Zalo chạy long polling, tham chiếu Infrastructure. Chạy migration khi khởi động rồi mới nhận tin.
  - `Zalo/ZaloOptions`: cấu hình `Zalo:BotToken`, `Zalo:OwnerChatId`, kiểm tra bằng `ValidateOnStart`.
  - `Zalo/ZaloBotClient`: typed `HttpClient` (`GetUpdateAsync`, `SendMessageAsync`); JSON snake_case qua `JsonNamingPolicy.SnakeCaseLower`.
  - `Zalo/ZaloModels`: các record DTO; `Zalo/ZaloApiException`: lỗi `ok: false` từ Zalo.
  - `Worker`: vòng lặp `getUpdates`, chỉ xử lý tin từ `OwnerChatId`, lỗi thì chờ 5 giây rồi thử lại. Mỗi tin nhắn tạo một scope (`IServiceScopeFactory.CreateAsyncScope`) để lấy `CommandHandler`; cắt câu trả lời ở 2000 ký tự.
  - `ReminderWorker`: `PeriodicTimer` 30 giây (chạy ngay lần đầu, nên nhắc lỡ lúc bot tắt được gửi khi bật lại); mỗi lượt một scope; gửi tin trước rồi mới `MarkSentAsync` (thà trùng một tin còn hơn mất nhắc); log chỉ ghi id.
  - `TimeProvider.System` đăng ký Singleton.
  - Package: `Microsoft.Extensions.Hosting`, `Microsoft.Extensions.Http` (10.0.16).

- `tests/TroLy.Core.Tests`: xUnit (mẫu `dotnet new xunit`: xunit 2.9.3, xunit.runner.visualstudio, Microsoft.NET.Test.Sdk, coverlet.collector), chỉ tham chiếu Core.
  - `ReminderTimeParserTests`, `CommandHandlerTests`.
  - `Fakes/`: `FixedTimeProvider` (đồng hồ cố định), `FakeNoteRepository`, `FakeReminderRepository` (lưu trong `List`, id tăng dần không dùng lại).
- `.github/workflows/ci.yml`: GitHub Actions trên `ubuntu-latest`, chạy restore → build → test (Release) khi push lên `main` và khi có PR. `permissions: contents: read`, không dùng secret.

Dự kiến, thêm dần khi cần: `src/TroLy.Web` (Blazor), `src/TroLy.Tray` (biểu tượng khay Windows).

Quy trình Git: mỗi buổi một nhánh `feat/...`, gộp vào `main` qua Pull Request.
`main` có ruleset `protect-main` (từ 2026-12-31): bắt buộc PR và check `build-test` xanh, chặn force push và xoá nhánh, không ai được bypass. Cập nhật tài liệu (PLAN.md, CLAUDE.md) cũng phải đi qua nhánh và PR, không push thẳng lên `main`.
Repo công khai từ 2026-12-30: `github.com/mrlazibabi/troly-assistant` (tên cũ `ZL_Assistant`). Commit dùng email noreply của GitHub; GitHub đang bật chặn push lộ email (lỗi `GH007`).
Phát hành: annotated tag `vX.Y.Z` trên `main` (`git tag -a`), rồi tạo GitHub Release. Trước mỗi lần phát hành chạy `gitleaks git --redact -v` và tìm chính giá trị token, chat id trong `git log --all -p` (xem D5 trong `docs/lessons/buoi-05.md`).
Dependabot security updates đang bật: CI tự build và test PR của Dependabot; vẫn phải chạy thử bot trên máy trước khi merge.
Lõi không phụ thuộc Zalo; kênh Zalo là một lớp riêng để đổi được kênh khác.

## Quy ước code

- Tên trong code và commit message bằng tiếng Anh. Tin nhắn bot gửi người dùng bằng tiếng Việt.
- Commit theo Conventional Commits: `feat:`, `fix:`, `docs:`, `test:`, `refactor:`, `chore:`, `ci:`.
- Bật Nullable; dùng async/await cho mọi thao tác IO và truyền `CancellationToken` xuống dưới.
- Thời gian lưu dạng UTC (`DateTimeOffset`), hiển thị theo múi giờ `Asia/Ho_Chi_Minh`. Chỉ đổi sang giờ Việt Nam ở 2 chỗ: khi đọc giờ người dùng gõ và khi hiển thị (`VietnamTime`).
- Lấy giờ hiện tại qua `TimeProvider` (`clock.GetUtcNow()`), không gọi thẳng `DateTimeOffset.UtcNow` trong code cần test. Hàm tính toán theo giờ nhận `now` làm tham số (ví dụ `ReminderTimeParser`).
- Cột `DateTimeOffset` mới mà cần lọc hay sắp xếp trong SQL thì dùng `HasConversion<DateTimeOffsetToBinaryConverter>()`; nếu không, SQLite báo lỗi lúc chạy (build vẫn qua). Không đổi kiểu cột đã có dữ liệu khi chưa có kế hoạch chuyển dữ liệu.
- Package EF Core phải cùng số phiên bản chính với .NET: dự án ở .NET 10 (LTS) thì dùng EF Core `10.0.x`, và công cụ `dotnet-ef` cũng `10.0.x`. Khi `dotnet add package` thì luôn ghi `--version`, vì bản mới nhất (11) chỉ chạy trên .NET 11.
- Trong truy vấn EF (trên `db.<Bảng>`) chỉ dùng thứ dịch được sang SQL. Hàm C# tự viết (ví dụ `VietnameseText.RemoveDiacritics`) chỉ gọi sau khi đã `ToListAsync`; nếu không, build vẫn qua nhưng chạy sẽ ném `InvalidOperationException`.
- Ràng buộc dữ liệu (độ dài, rỗng) kiểm tra trong code C#, vì SQLite không kiểm tra `HasMaxLength`. Kiểm tra trên đúng giá trị sẽ lưu (sau `Trim()`).
- `DbContext`, repository và `CommandHandler` là **Scoped**. Không inject chúng vào Singleton (`Worker`, `BackgroundService` nói chung): tạo scope cho mỗi đơn vị công việc. Lỗi captive dependency chỉ bị phát hiện ở môi trường Development.
- Id là mã cố định (SQLite `AUTOINCREMENT`), không dùng lại kể cả khi xoá hết. Không đánh số lại hay hiển thị số thứ tự thay cho id, vì `/xoa` và nhắc việc trỏ theo id.
- Phần bắt lệnh phải chịu được kiểu gõ trên điện thoại: chữ hoa đầu câu, dấu cách thừa, xuống dòng.
- Test: không dùng giờ thật (truyền `now` cố định hoặc `FixedTimeProvider`), không dùng SQLite hay Zalo (dùng đồ giả trong `Fakes/`). Chuỗi nhiều dòng chỉ kiểm tra bằng `StartsWith`/`Contains`, vì file trên Windows là CRLF còn trên CI Linux là LF. Logic mới không tầm thường thì kèm test; test mới phải được thấy đỏ một lần.

## Bảo mật (bắt buộc, repo đã công khai)

- **Không bao giờ** đưa secret vào repo, log hay chat: token Zalo, API key, chat id. `appsettings.json` chỉ chứa giá trị rỗng.
- Token Zalo nằm trong **đường dẫn** URL (`/bot<token>/sendMessage`). Log mặc định của HttpClient trong .NET chỉ che query string, không che đường dẫn, nên sẽ ghi lộ token. Phải hạ mức log của `System.Net.Http.HttpClient` xuống Warning, hoặc tự ghi log không kèm token. Thông báo lỗi cũng không được chứa URL đầy đủ.
  - Đang áp dụng 2 lớp: `"System.Net.Http.HttpClient": "Warning"` trong `appsettings.json`, và `.RemoveAllLoggers()` khi đăng ký `AddHttpClient<ZaloBotClient>`. Client mới gọi Zalo cũng phải có `.RemoveAllLoggers()`.
  - Token có dạng `<id>:<bí mật>`. Đường dẫn tương đối phải bắt đầu bằng `./` (`$"./bot{token}/{method}"`); nếu không, .NET coi `bot<id>` là scheme và **in phần đầu token trong câu báo lỗi exception**. `RemoveAllLoggers()` không chặn được loại lỗi này.
  - Kiểm tra log bằng cách tìm **chính giá trị token** (từng phần trước và sau `:`), dùng `Select-String -SimpleMatch -Quiet`. Đừng chỉ tìm chữ `/bot` (xem bước 8b trong `docs/lessons/buoi-03.md`). Mỗi lần kiểm tra phải có **đối chứng**: tìm thêm một chuỗi chắc chắn có trong log (ví dụ `Bot started`) và phải ra `True`, nếu không thì `False` có thể chỉ vì file rỗng. Đợi khoảng 10 giây sau sự kiện cần kiểm tra rồi mới Ctrl+C, vì Ctrl+C dừng cả `Tee-Object`.
  - Không ghi log nội dung tin nhắn hay chat id; chỉ ghi loại sự kiện.
  - EF Core: `"Microsoft.EntityFrameworkCore": "Warning"` trong `appsettings.json`; **không** bật `EnableSensitiveDataLogging` (sẽ in nội dung ghi chú). Kiểm tra bằng cách gửi một ghi chú có chữ lạ rồi tìm chữ đó trong log (bước 7, `docs/lessons/buoi-04.md`).
  - Người dùng dán lỗi vào chat: nhắc họ che token và chat id trước khi dán.
- Bot chỉ xử lý tin từ `OwnerChatId`; tin của người khác thì bỏ qua.
- CI không cần và không được chứa secret: không thêm token Zalo hay API key vào GitHub Secrets để "test thật". Workflow giữ `permissions: contents: read`, không dùng `pull_request_target` (chạy code PR của người lạ với quyền cao).
- File SQLite (`*.db`) chứa dữ liệu cá nhân: không commit, phải có sao lưu.
- Trước mỗi commit: chạy `git status` và xem diff. Nếu lỡ lộ secret: **reset token hoặc key ngay**, vì xoá khỏi lịch sử Git là chưa đủ.
- Dữ liệu gửi sang Claude API phải ở mức tối thiểu. Tính năng AI là tuỳ chọn và tắt được.

## Ràng buộc của Zalo Bot (điều khoản cập nhật 17/12/2025)

- Gói miễn phí: 3.000 tin gửi mỗi tháng, tối đa 50 người dùng mỗi bot. Nên gộp tin và đếm hạn mức.
- `getUpdates` (long polling) và webhook không dùng cùng lúc được. Mỗi tin tối đa 2.000 ký tự, tin dài hơn phải cắt.
- Zalo hiển thị `\r\n` thành 2 lần xuống dòng. File code trên máy là CRLF (`core.autocrlf=true`), nên raw string `"""` chứa `\r\n`. `Worker` gọi `reply.ReplaceLineEndings("\n")` trước khi cắt và gửi; tin gửi từ chỗ khác (ví dụ `ReminderWorker`) có nhiều dòng thì cũng phải làm vậy.
- Lỗi `404 Not Found` từ Zalo API gần như luôn là token sai (thừa dấu cách, còn `<>`, dán token cũ).
- Phải báo cho người dùng biết đây là bot tự động và bot lưu những dữ liệu gì (lệnh `/start`).
- Nội dung do AI tạo phải gắn nhãn rõ ràng, theo một định dạng cố định (ví dụ tiền tố `[AI]`).
- Không dùng tên hoặc logo Zalo làm tên dự án hay biểu tượng. README phải ghi rõ dự án không liên kết với Zalo hay VNG. Không chép mã hay tài liệu của Zalo vào repo.

## Giấy phép và nguồn bên thứ ba

- Dự án dùng giấy phép MIT. Trước khi thêm package mới, kiểm tra giấy phép: MIT, Apache, BSD thì dùng được; GPL hay AGPL thì hỏi người dùng trước.
- Âm lịch: tự viết theo công thức thiên văn (sách của Jean Meeus) và mô tả thuật toán của Hồ Ngọc Đức, có ghi công. Không chép code của người khác khi chưa rõ giấy phép.
- Thời tiết từ Open-Meteo: miễn phí cho mục đích phi thương mại, phải ghi nguồn (CC BY 4.0).
- Icon, font, ảnh (biểu tượng khay ở buổi 13, ảnh trong README): chỉ dùng loại có giấy phép mở (ví dụ Fluent UI System Icons, Lucide) và ghi nguồn. Không lấy ảnh hay icon trôi nổi trên mạng.
- README và tài liệu không đưa ra tuyên bố không chứng minh được ("an toàn tuyệt đối", "chính thức").
- Thu thập tối thiểu: không thêm trường dữ liệu "cho chắc". Không lưu dữ liệu nhạy cảm như số CCCD, mật khẩu, số tài khoản.
- Dự án phi thương mại. Nếu có đề xuất thêm thanh toán, tài khoản cho người khác, hay theo dõi người dùng: dừng lại, nhắc người dùng rằng nghĩa vụ pháp lý sẽ thay đổi (xem Nhật ký quyết định trong PLAN.md).

## Giữ tài liệu cập nhật

Khi có thay đổi quan trọng, nhắc người dùng một dòng ở cuối câu trả lời, kèm nội dung cụ thể nên sửa, theo dạng: `📌 Nên cập nhật PLAN.md: ...`

- Cập nhật **PLAN.md** khi: xong một buổi, đổi thứ tự hoặc phạm vi, có quyết định mới (ghi vào Nhật ký quyết định), hoặc một câu hỏi mở đã có câu trả lời.
- Cập nhật **CLAUDE.md** khi: thêm hoặc xoá project, đổi lệnh build hay test, thêm package hoặc dịch vụ ngoài, có quy ước hoặc quy tắc bảo mật mới.
