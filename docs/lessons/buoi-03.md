# Buổi 3: Bot Zalo đầu tiên

Khoảng 2,5–3 giờ, chia làm 2 phần: **Phần A** (bước 0–4) và **Phần B** (bước 5–9). Đánh dấu `[x]` khi xong mỗi bước.

**Mục tiêu:** bạn nhắn "hi" trên Zalo, bot trả lời. Log **không** chứa token.

**Học được:**
- `BackgroundService`: dịch vụ chạy nền, vòng lặp chạy mãi đến khi tắt
- `HttpClient` qua `IHttpClientFactory` (typed client)
- Options pattern: đọc cấu hình vào class, kiểm tra ngay khi khởi động
- Đọc ghi JSON bằng `System.Text.Json`
- Long polling, và cách giữ secret không lọt ra log

**Kiến trúc sau buổi này:**

```
Zalo ◄──HTTP──► ZaloBotClient ◄── Worker (vòng lặp long polling)
                     ▲
                ZaloOptions ◄── user-secrets (token, chat id)
```

Mọi thứ liên quan đến Zalo nằm trong thư mục `src/TroLy.Bot/Zalo/`. Buổi 4 mới nối bot với phần ghi chú (Core và Infrastructure).

**Tài liệu API** (đọc tham khảo, không chép vào repo): https://bot.zapps.me/docs/

---

## Phần A

## - [x] Bước 0: Tạo nhánh và cài package

```powershell
git switch main
git pull
git switch -c feat/zalo-bot
dotnet add src/TroLy.Bot package Microsoft.Extensions.Hosting --version 10.0.16
dotnet add src/TroLy.Bot package Microsoft.Extensions.Http --version 10.0.16
dotnet build
```

- **`Microsoft.Extensions.Hosting`**: template tạo sẵn với bản 10.0.14. Ta nâng lên 10.0.16 cho khớp với EF Core và để có các bản vá bảo mật mới.
- **`Microsoft.Extensions.Http`**: cung cấp `AddHttpClient`, tức `IHttpClientFactory`. Giấy phép MIT.
- Nhớ quy tắc trong CLAUDE.md: luôn ghi `--version 10.0.x`.

## - [x] Bước 1: Thí nghiệm: Zalo có giữ tin nhắn gửi lúc bot đang tắt không?

Đây là câu hỏi mở trong PLAN.md. Câu trả lời quyết định chuyện bot có cần chạy liên tục hay không.

1. Mở Zalo, nhắn cho bot: `test hàng đợi`
2. **Đợi khoảng 1 phút**, trong lúc đó không chạy gì.
3. Chạy trong terminal của bạn, tại `E:\MyApp\TroLy`:

```powershell
$s = dotnet user-secrets list --project src/TroLy.Bot --json | Select-Object -Skip 1 | Select-Object -SkipLast 1 | ConvertFrom-Json
$r = Invoke-RestMethod -Method Post -Uri "https://bot-api.zaloplatforms.com/bot$($s.'Zalo:BotToken')/getUpdates" -ContentType "application/json" -Body '{"timeout":"5"}'
"ok=$($r.ok) | error=$($r.error_code) | event=$($r.result.event_name) | text=$($r.result.message.text)"
```

Lệnh này chỉ in ra `ok`, mã lỗi, loại sự kiện và nội dung tin, **không in id**. Báo lại cho Claude đúng dòng đó.

- Thấy `text=test hàng đợi`: Zalo **có giữ** tin nhắn. Tắt bot một lúc cũng không mất tin.
- Thấy `error=408`: Zalo **không giữ**. Tin gửi lúc bot tắt sẽ mất, nên buổi 12 (chạy 24/7) càng quan trọng.

## - [x] Bước 2: `appsettings.json`: khai báo khoá rỗng và chặn log lộ token

Thay toàn bộ `src/TroLy.Bot/appsettings.json` bằng:

```json
{
  "Logging": {
    "LogLevel": {
      "Default": "Information",
      "Microsoft.Hosting.Lifetime": "Information",
      "System.Net.Http.HttpClient": "Warning"
    }
  },
  "Zalo": {
    "BotToken": "",
    "OwnerChatId": ""
  }
}
```

- **Mục `Zalo` để rỗng**: để người đọc code biết app cần 2 khoá này. Giá trị thật nằm trong user-secrets. Khi chạy, .NET đọc `appsettings.json` trước rồi mới đọc user-secrets, nên **user-secrets ghi đè** giá trị rỗng.
- **`"System.Net.Http.HttpClient": "Warning"`**: mỗi lần gửi request, HttpClient ghi một dòng log ở mức Information kiểu `Start processing HTTP request POST https://bot-api.zaloplatforms.com/bot<TOKEN>/getUpdates`. .NET chỉ che phần query string (`?a=b`) chứ **không che đường dẫn**, mà token Zalo lại nằm ngay trong đường dẫn. Hạ mức log xuống Warning thì những dòng này không được ghi nữa.
- Đây là **lớp bảo vệ thứ nhất**. Lớp thứ hai nằm trong code, ở Bước 6.

## - [x] Bước 3: `ZaloOptions`: đọc cấu hình vào class

**3a.** Tạo thư mục `src/TroLy.Bot/Zalo` và file `Zalo/ZaloOptions.cs`:

```csharp
namespace TroLy.Bot.Zalo;

public sealed class ZaloOptions
{
    public const string SectionName = "Zalo";

    public string BotToken { get; set; } = "";
    public string OwnerChatId { get; set; } = "";
}
```

- **Options pattern**: thay vì rải `configuration["Zalo:BotToken"]` khắp nơi (gõ sai tên khoá là ra `null` mà không ai báo), ta gom cấu hình vào một class có kiểu rõ ràng.
- **`sealed`**: không cho class khác kế thừa. Class chỉ chứa dữ liệu thì không cần kế thừa.
- **`const string SectionName`**: tên mục trong cấu hình, viết một chỗ để khỏi gõ chuỗi `"Zalo"` nhiều nơi.

**3b.** Trong `src/TroLy.Bot/Program.cs`, thêm `using TroLy.Bot.Zalo;` ở đầu file. Ngay sau dòng `var builder = ...`, thêm:

```csharp
builder.Services.AddOptions<ZaloOptions>()
    .Bind(builder.Configuration.GetSection(ZaloOptions.SectionName))
    .Validate(o => !string.IsNullOrWhiteSpace(o.BotToken), "Zalo:BotToken is missing")
    .Validate(o => !string.IsNullOrWhiteSpace(o.OwnerChatId), "Zalo:OwnerChatId is missing")
    .ValidateOnStart();
```

- **`Bind`**: chép các giá trị trong mục `Zalo` vào các thuộc tính cùng tên của `ZaloOptions`.
- **`Validate`**: điều kiện bắt buộc, kèm câu báo lỗi. Câu báo lỗi chỉ nêu **tên khoá**, không bao giờ in giá trị.
- **`ValidateOnStart`**: kiểm tra ngay khi app khởi động. Thiếu token thì app dừng ngay với thông báo rõ ràng, thay vì chạy được nửa chừng rồi mới gặp lỗi 404 khó hiểu.
- `Services` là **DI container** (dependency injection, "tiêm phụ thuộc"). Bạn đăng ký các class vào đây; class nào cần cái gì thì khai báo trong constructor, và framework tự tạo rồi truyền vào. Đây là cách chuẩn hơn so với việc tự `new` như ở `TroLy.Cli`.

`dotnet build` phải ra 0 lỗi.

## - [x] Bước 4: Các record mô tả JSON của Zalo

Theo tài liệu, khi có tin nhắn, `getUpdates` trả về dạng:

```json
{
  "ok": true,
  "result": {
    "event_name": "message.text.received",
    "message": {
      "message_id": "...",
      "date": 1750316131602,
      "from": { "id": "...", "display_name": "...", "is_bot": false },
      "chat": { "id": "...", "chat_type": "PRIVATE" },
      "text": "Xin chào"
    }
  }
}
```

Khi lỗi thì trả về `{ "ok": false, "error_code": 408, "description": "..." }`. Mã 408 nghĩa là hết thời gian chờ mà không có tin mới.

Tạo file `Zalo/ZaloModels.cs`:

```csharp
namespace TroLy.Bot.Zalo;

public record ZaloResponse<T>(bool Ok, T? Result, int? ErrorCode, string? Description);

public record ZaloUpdate(string EventName, ZaloMessage? Message);

public record ZaloMessage(string MessageId, long Date, ZaloUser From, ZaloChat Chat, string? Text);

public record ZaloUser(string Id, string? DisplayName, bool IsBot);

public record ZaloChat(string Id, string ChatType);

public record ZaloSentMessage(string MessageId, long Date);
```

- **DTO** (Data Transfer Object): class hoặc record chỉ để chứa dữ liệu đi và về qua mạng, không có logic.
- **`ZaloResponse<T>`**: phần vỏ chung của mọi phản hồi. `T` là **generic**, tức "kiểu sẽ điền sau": `getUpdates` dùng `ZaloResponse<ZaloUpdate>`, còn `sendMessage` dùng `ZaloResponse<ZaloSentMessage>`.
- **`?`** (như `T?`, `int?`, `string?`): có thể không có. Thành công thì không có `error_code`; tin nhắn ảnh thì không có `text`.
- **`ErrorCode` và `error_code`**: C# đặt tên kiểu PascalCase, còn JSON của Zalo dùng snake_case. Ở Bước 5, ta bảo bộ đọc JSON tự chuyển đổi giữa hai kiểu, nên không phải ghi tên từng trường.
- **`long Date`**: thời điểm gửi, tính bằng **mili giây** kể từ 1/1/1970 (Unix time). Số này vượt quá giới hạn của `int`.
- Ta chỉ khai báo những trường cần dùng. Trường nào có trong JSON mà không có trong record thì bị bỏ qua.

`dotnet build` rồi commit:

```powershell
git add .
git commit -m "feat: add Zalo options and API models"
```

Hết **Phần A**, nghỉ được ở đây.

---

## Phần B

## - [x] Bước 5: `ZaloBotClient`: gọi API Zalo

**5a.** Tạo file `Zalo/ZaloApiException.cs`:

```csharp
namespace TroLy.Bot.Zalo;

public class ZaloApiException(int? errorCode, string? description)
    : Exception($"Zalo API error {errorCode}: {description}")
{
    public int? ErrorCode { get; } = errorCode;
}
```

- Đây là **exception riêng** cho lỗi do Zalo trả về. Nhờ vậy ta phân biệt được với lỗi mạng (`HttpRequestException`), và sau này dễ xử lý riêng, ví dụ lỗi 429 là hết hạn mức tin trong tháng.
- Thông báo lỗi chỉ gồm mã lỗi và mô tả của Zalo, **không có URL**, nên không lộ token.

**5b.** Tạo file `Zalo/ZaloBotClient.cs`:

```csharp
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace TroLy.Bot.Zalo;

public sealed class ZaloBotClient(HttpClient http, IOptions<ZaloOptions> options)
{
    private const int NoNewEventsErrorCode = 408;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower
    };

    public async Task<ZaloUpdate?> GetUpdateAsync(int timeoutSeconds, CancellationToken ct)
    {
        var response = await PostAsync<ZaloUpdate>(
            "getUpdates", new { timeout = timeoutSeconds.ToString() }, ct);

        if (response.Ok)
            return response.Result;

        if (response.ErrorCode == NoNewEventsErrorCode)
            return null;

        throw new ZaloApiException(response.ErrorCode, response.Description);
    }

    private async Task<ZaloResponse<T>> PostAsync<T>(string method, object body, CancellationToken ct)
    {
        using var httpResponse = await http.PostAsJsonAsync(
            $"./bot{options.Value.BotToken}/{method}", body, Json, ct);

        var response = await httpResponse.Content.ReadFromJsonAsync<ZaloResponse<T>>(Json, ct);
        return response ?? throw new ZaloApiException((int)httpResponse.StatusCode, "Empty response body");
    }
}
```

**Giải thích:**
- **`HttpClient http` trong constructor**: ta không tự `new HttpClient()`. Ở Bước 6, `IHttpClientFactory` sẽ tạo và truyền vào. Tự `new HttpClient()` mỗi lần gọi sẽ làm cạn kết nối mạng (socket exhaustion), một lỗi kinh điển.
- **`IOptions<ZaloOptions>`**: cấu hình từ Bước 3, được DI truyền vào. `options.Value.BotToken` là token.
- **`static readonly JsonSerializerOptions`**: cấu hình đọc ghi JSON. `SnakeCaseLower` chuyển `ErrorCode` thành `error_code`. Khai báo `static` để chỉ tạo **một lần** cho cả chương trình; tạo lại mỗi lần gọi sẽ chậm.
- **`new { timeout = ... }`**: *anonymous object*, tức đối tượng không cần khai báo class, khi ghi ra JSON sẽ thành `{"timeout":"30"}`. Tài liệu ghi `timeout` là kiểu String, nên ta `.ToString()`.
- **Hằng số `NoNewEventsErrorCode`**: đặt tên cho số 408 để người đọc hiểu ngay. Một con số trơ trọi giữa code (*magic number*) thì khó hiểu.
- **Vì sao 408 trả về `null` mà không ném lỗi**: hết 30 giây không có tin mới là chuyện **bình thường** của long polling, không phải lỗi.
- **`PostAsync<T>`**: hàm chung cho mọi lệnh gọi API, nên `getUpdates` và `sendMessage` không phải viết lặp.
  - `$"./bot{token}/{method}"` là đường dẫn tương đối, được ghép vào `BaseAddress` khai báo ở Bước 6.
  - ⚠️ **Bắt buộc có `./` ở đầu.** Token Zalo có dạng `<số>:<chuỗi bí mật>`. Thiếu `./` thì `.NET` hiểu phần trước dấu `:` là *scheme* (giống `https:`), coi cả chuỗi là URL tuyệt đối và ném `NotSupportedException`. Tệ hơn, câu báo lỗi đó **in luôn phần đầu token** ra log. Theo chuẩn URL (RFC 3986), đường dẫn tương đối có dấu `:` ở đoạn đầu thì phải bắt đầu bằng `./`.
  - **Không** gọi `EnsureSuccessStatusCode()`: Zalo trả lỗi bên trong JSON (`ok: false`), nên ta luôn đọc JSON để lấy mã lỗi.
- **`using var httpResponse`**: tự giải phóng phản hồi HTTP sau khi đọc xong.
- **`??` (null-coalescing)**: nếu vế trái là `null` thì lấy vế phải, ở đây là ném exception.

### - [x] 🧩 Bài tập 1: tự viết `SendMessageAsync`

Thêm vào `ZaloBotClient`, ngay dưới `GetUpdateAsync`:

```csharp
public async Task SendMessageAsync(string chatId, string text, CancellationToken ct)
{
    // bạn tự viết
}
```

- Gọi `PostAsync<ZaloSentMessage>` với method `"sendMessage"`, và body là anonymous object gồm `chat_id` và `text`. Tên trường lấy theo tài liệu API.
- Nếu `response.Ok` là `false` thì ném `ZaloApiException`, giống dòng cuối của `GetUpdateAsync`.
- Hàm trả về `Task` (không có `<T>`) nên không cần `return` giá trị nào.

## - [x] Bước 6: Đăng ký HttpClient (lớp bảo vệ token thứ hai)

Trong `Program.cs`, ngay sau đoạn `AddOptions` ở Bước 3, thêm:

```csharp
builder.Services.AddHttpClient<ZaloBotClient>(client =>
    {
        client.BaseAddress = new Uri("https://bot-api.zaloplatforms.com/");
        client.Timeout = TimeSpan.FromSeconds(45);
    })
    .RemoveAllLoggers()
    .UseSocketsHttpHandler((handler, _) => handler.PooledConnectionLifetime = TimeSpan.FromMinutes(5))
    .SetHandlerLifetime(Timeout.InfiniteTimeSpan);
```

- **`AddHttpClient<ZaloBotClient>`**: kiểu *typed client*. Factory tạo một `HttpClient` đã cấu hình sẵn rồi truyền vào constructor của `ZaloBotClient`.
- **`BaseAddress`**: phần đầu chung của URL. Phải có dấu `/` ở cuối, nếu không thì đường dẫn tương đối sẽ bị ghép sai.
- **`Timeout = 45 giây`**: mỗi lần long polling, Zalo giữ kết nối tối đa 30 giây. Đặt 45 giây để dư cho độ trễ mạng. Mặc định là 100 giây, quá lâu nếu mạng bị treo.
- **`RemoveAllLoggers()`** ⭐: **lớp bảo vệ thứ hai**. Lệnh này gỡ hẳn bộ ghi log của client này. Kể cả khi sau này ai đó hạ mức log ở Bước 2 xuống `Debug` để gỡ lỗi, URL chứa token vẫn không bị ghi ra. Bảo vệ bằng code chắc chắn hơn bảo vệ bằng file cấu hình.
- **`UseSocketsHttpHandler` + `PooledConnectionLifetime` + `SetHandlerLifetime(Infinite)`**: `Worker` sống suốt đời app nên giữ mãi một `ZaloBotClient`. Ba dòng này để kết nối mạng tự làm mới sau mỗi 5 phút, nhờ vậy không bị kẹt khi địa chỉ IP của máy chủ Zalo thay đổi. Đây là cách Microsoft khuyên dùng cho trường hợp client sống lâu.

`dotnet build` phải ra 0 lỗi.

## - [x] Bước 7: `Worker`: vòng lặp long polling

**Long polling** là cách app hỏi Zalo "có tin mới không?". Zalo giữ câu hỏi đó tối đa 30 giây: có tin thì trả lời ngay, hết giờ thì trả 408. Nhận xong thì app hỏi tiếp, lặp mãi. Cách này không cần địa chỉ công khai như webhook.

Thay toàn bộ `src/TroLy.Bot/Worker.cs` bằng:

```csharp
using Microsoft.Extensions.Options;
using TroLy.Bot.Zalo;

namespace TroLy.Bot;

public sealed class Worker(ZaloBotClient zalo, IOptions<ZaloOptions> options, ILogger<Worker> logger)
    : BackgroundService
{
    private const int PollTimeoutSeconds = 30;
    private const int MaxMessageLength = 2000;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("Bot started, waiting for messages");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var update = await zalo.GetUpdateAsync(PollTimeoutSeconds, stoppingToken);
                if (update?.Message is null)
                    continue;

                if (update.Message.Chat.Id != options.Value.OwnerChatId)
                {
                    logger.LogWarning("Ignored a message from a non-owner chat");
                    continue;
                }

                await HandleAsync(update, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Polling failed, retrying in 5 seconds");
                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
            }
        }
    }

    private async Task HandleAsync(ZaloUpdate update, CancellationToken ct)
    {
        // Bài tập 2
    }
}
```

**Giải thích:**
- **`BackgroundService`**: lớp cha cho dịch vụ chạy nền. `ExecuteAsync` chạy khi app khởi động. `stoppingToken` được kích hoạt khi bạn bấm Ctrl+C.
- **`update?.Message is null`**: `?.` nghĩa là nếu `update` là `null` (hết giờ, không có tin) thì cả biểu thức thành `null`, không bị lỗi. Không có tin thì `continue` để hỏi tiếp.
- **Kiểm tra `OwnerChatId`**: quy tắc bảo mật bắt buộc. Ai cũng tìm được bot của bạn trên Zalo, nhưng bot chỉ phục vụ chủ. Log cảnh báo **không ghi chat id** của người lạ, vì đó cũng là dữ liệu cá nhân.
- **`catch (OperationCanceledException) when (...)`**: `when` là *exception filter*, tức chỉ bắt lỗi khi điều kiện đúng. Bấm Ctrl+C làm request đang chờ bị huỷ, và đó là chuyện bình thường, nên `break` để thoát vòng lặp êm.
- **`catch (Exception ex)` + chờ 5 giây**: mất mạng, Zalo bảo trì (503)... thì ghi log rồi thử lại sau 5 giây. Thiếu khoảng chờ này, khi mất mạng vòng lặp sẽ quay liên tục, ghi hàng nghìn dòng log mỗi giây.
- Log **không ghi nội dung tin nhắn** (dữ liệu cá nhân), chỉ ghi loại sự kiện.

### - [x] 🧩 Bài tập 2: tự viết `HandleAsync`

Yêu cầu:
1. Ghi log loại sự kiện: `logger.LogInformation("Received {EventName}", update.EventName);`
   - `{EventName}` là *structured logging* (log có cấu trúc): giá trị được lưu thành một trường riêng, tìm kiếm dễ hơn so với nối chuỗi. Đừng dùng `$"..."` trong lời gọi log.
2. Lấy `var message = update.Message!;`. Dấu `!` báo cho trình biên dịch "chỗ này chắc chắn không null", vì ta đã kiểm tra ở `ExecuteAsync`.
3. Soạn câu trả lời:
   - Nếu `message.Text` là `null` (ảnh, sticker...): `"Mình mới hiểu tin nhắn chữ thôi."`
   - Ngược lại: `$"Bạn vừa gửi: {message.Text}"`
4. Nếu câu trả lời dài hơn `MaxMessageLength`, cắt bớt còn `MaxMessageLength - 1` ký tự và thêm `"…"` vào cuối. Gợi ý: dùng range `reply[..n]` như ở buổi 1.
   - *Câu hỏi để nghĩ:* vì sao câu trả lời có thể vượt 2000 ký tự, dù tin người dùng gửi tối đa cũng chỉ 2000?
5. Gửi: `await zalo.SendMessageAsync(message.Chat.Id, reply, ct);`

## - [x] Bước 8: Chạy thử

**8a. Lần chạy đầu**

```powershell
dotnet build
dotnet run --project src/TroLy.Bot
```

Phải thấy dòng log `Bot started, waiting for messages`. Mở Zalo và nhắn `hi`, bot phải trả lời `Bạn vừa gửi: hi`. Thử thêm:

| Gửi | Bot trả lời |
|---|---|
| `hi` | `Bạn vừa gửi: hi` |
| `Gọi mẹ lúc 7 giờ` | `Bạn vừa gửi: Gọi mẹ lúc 7 giờ` (tiếng Việt có dấu đúng) |
| Một sticker hoặc ảnh | `Mình mới hiểu tin nhắn chữ thôi.` |

Bấm **Ctrl+C**: app phải dừng êm, không hiện exception đỏ.

**8b. Kiểm tra log không có token** ⭐ (một nửa mục tiêu của buổi)

Chạy lại với mức log **cao nhất** (`Trace`) và ghi toàn bộ log ra file:

```powershell
$env:Logging__LogLevel__Default = "Trace"
dotnet run --project src/TroLy.Bot *>&1 | Tee-Object -FilePath "$env:TEMP\troly-bot.log"
```

Nhắn `hi` cho bot, đợi bot trả lời, rồi Ctrl+C. Sau đó:

```powershell
Remove-Item Env:Logging__LogLevel__Default
$s = dotnet user-secrets list --project src/TroLy.Bot --json | Select-Object -Skip 1 | Select-Object -SkipLast 1 | ConvertFrom-Json
$parts = $s.'Zalo:BotToken'.Split(':')
"Token trong log: " + (Select-String -Path "$env:TEMP\troly-bot.log" -SimpleMatch -Pattern $parts -Quiet)
"URL trong log: " + (Select-String -Path "$env:TEMP\troly-bot.log" -Pattern "zaloplatforms" -Quiet)
Remove-Item "$env:TEMP\troly-bot.log"
```

- Đoạn này tìm **chính token** trong log: tách token theo dấu `:` rồi tìm **từng phần**. `-Quiet` chỉ in `True` hoặc `False`, không in dòng log, nên không lộ gì ra màn hình.
- Phải ra **2 dòng `False`** thì mới đạt ✅. Có dòng `True` thì báo Claude (chỉ báo True hay False, **không dán log**), và xoá file log.
- Vì sao không chỉ tìm chữ `/bot`? Một exception có thể in token theo dạng khác, ví dụ `'bot123' scheme`. Tìm đúng giá trị token là chắc chắn nhất.
- Nhờ `RemoveAllLoggers()`, kể cả ở mức `Trace` thì HttpClient cũng không ghi gì.

**8c. Thiếu token thì app báo lỗi rõ ràng**

```powershell
dotnet run --project src/TroLy.Bot -- --Zalo:BotToken=
```

Tham số dòng lệnh ghi đè user-secrets, ở đây đặt token thành rỗng. App phải dừng ngay với lỗi chứa `Zalo:BotToken is missing`.

## - [ ] Bước 9: Review rồi commit

1. `dotnet build` ra 0 cảnh báo.
2. Nhờ Claude review: `ZaloBotClient.cs`, `Worker.cs`, `Program.cs`.
3. Sau review:

```powershell
git status
git diff
git add .
git commit -m "feat: add Zalo bot with long polling and owner-only replies"
git push -u origin feat/zalo-bot
```

**Trước khi commit**, đọc kỹ `git diff`, nhất là `appsettings.json`: mục `Zalo` phải **rỗng**. Mở Pull Request, gộp vào `main`, rồi trên máy chạy `git switch main` và `git pull`.

---

**Ghi chú:**
- Mỗi câu bot trả lời tính vào hạn mức **3.000 tin mỗi tháng**. Thử nghiệm thoải mái, nhưng đừng viết vòng lặp gửi tin.
- Buổi 4: thay chức năng nhắc lại tin (echo) bằng lệnh ghi chú thật (`/note`, `/ds`...), cộng thêm lệnh `/start` thông báo bot là tự động và lưu những dữ liệu gì.
