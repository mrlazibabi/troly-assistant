# TroLy
[![CI](https://github.com/mrlazibabi/troly-assistant/actions/workflows/ci.yml/badge.svg)](https://github.com/mrlazibabi/troly-assistant/actions/workflows/ci.yml)

Trợ lý cá nhân tự host, trò chuyện qua Zalo Bot: ghi chú và nhắc việc đúng giờ, ngay trong Zalo trên điện thoại. Viết bằng .NET 10.

> *A self-hosted personal assistant that runs as a Zalo Bot (Zalo is a widely used Vietnamese messaging app). Notes with diacritic-insensitive Vietnamese search, and reminders that fire on time. Built with .NET 10, EF Core and SQLite as a learning project.*

> **Lưu ý:** Dự án cá nhân, mã nguồn mở. **Không liên kết, không được tài trợ hay xác nhận bởi Zalo hoặc VNG.** Người tự chạy bot phải tự đọc và chấp nhận điều khoản sử dụng của Zalo Bot (xem [tài liệu Zalo Bot](https://bot.zapps.me/docs/)).

![Trò chuyện với TroLy trên Zalo](docs/images/demo.png)

## Tính năng (v0.1.0)

- **Ghi chú:** lưu, xem, xoá. Tìm không phân biệt hoa thường và dấu tiếng Việt, gõ `sua` vẫn ra `sữa`.
- **Nhắc việc:** đặt nhắc bằng giờ quen thuộc (`15:30`, `7h30`, `30p`, `25/12 9h`). Đến giờ, bot tự nhắn cho bạn. Nhắc đến hạn lúc bot đang tắt sẽ được gửi ngay khi bot bật lại.
- **Chỉ phục vụ chủ:** bot bỏ qua tin nhắn của mọi người khác.
- **Lệnh `/start`:** cho biết đây là bot tự động và bot lưu những dữ liệu gì.

## Lệnh

| Lệnh                     | Ví dụ                | Việc |
|--------------------------|----------------------|---|
| `note <nội dung>`        | `note mua sữa`       | Lưu ghi chú |
| `/ds`                    |                      | Xem các ghi chú |
| `/tim <từ khoá>`         | `/tim sua`           | Tìm ghi chú |
| `/xoa <số>`              | `/xoa 3`             | Xoá ghi chú |
| `/nhac <giờ> <nội dung>` | `/nhac 15:30 gọi mẹ` | Đặt nhắc việc |
| `/nhac`                  |                      | Xem các nhắc việc sắp tới |
| `/xoanhac <số>`          | `/xoanhac 2`         | Huỷ nhắc việc |
| `/start`                 |                      | Giới thiệu bot |

Cách viết giờ: `15:30`, `7h30`, `9h` (hôm nay, nếu đã qua thì ngày mai), `30p` (sau 30 phút), `25/12 9h` (ngày cụ thể, nếu đã qua thì năm sau). Giờ tính theo múi giờ Việt Nam.

## Công nghệ và kiến trúc

- **.NET 10**, C#, Worker Service (`BackgroundService`)
- **EF Core 10 + SQLite**, có migration
- **`IHttpClientFactory`** (typed client) tự viết để gọi Zalo Bot API qua long polling, không dùng thư viện bên thứ ba

```
src/
├── TroLy.Core            Lõi: ghi chú, nhắc việc, đọc giờ, xử lý lệnh. Không đụng IO, không biết Zalo
├── TroLy.Infrastructure  EF Core + SQLite: DbContext, repository, migration
├── TroLy.Bot             Kênh Zalo: nhận tin (long polling), gửi nhắc đúng giờ
└── TroLy.Cli             App console dùng chung lõi, để thử nhanh không cần Zalo
```

Phần xử lý lệnh (`CommandHandler`) nhận chuỗi và trả chuỗi, nên Bot và Cli dùng chung một logic. Muốn thêm kênh khác thì không phải viết lại lõi.

## Tự chạy

**Cần có:** [.NET 10 SDK](https://dotnet.microsoft.com/download), một tài khoản Zalo, và một bot tạo theo [tài liệu chính thức của Zalo Bot](https://bot.zapps.me/docs/) (để lấy token).

Hiện mới chạy thử trên Windows.

**1. Lấy mã nguồn**

```powershell
git clone https://github.com/mrlazibabi/troly-assistant.git
cd troly-assistant
```

**2. Lưu token** bằng [user-secrets](https://learn.microsoft.com/aspnet/core/security/app-secrets), nằm ngoài thư mục mã nguồn:

```powershell
dotnet user-secrets set "Zalo:BotToken" "<token của bot>" --project src/TroLy.Bot
```

**3. Lấy chat id của bạn.** Mở Zalo, nhắn bất kỳ gì cho bot. Trong vòng 30 giây, chạy:

```powershell
$token = Read-Host "Token"
$r = Invoke-RestMethod -Method Post -Uri "https://bot-api.zaloplatforms.com/bot$token/getUpdates" -ContentType "application/json" -Body '{"timeout":"30"}'
$r.result.message.chat.id
```

Rồi lưu lại:

```powershell
dotnet user-secrets set "Zalo:OwnerChatId" "<chat id vừa in ra>" --project src/TroLy.Bot
```

**4. Chạy bot**

```powershell
dotnet run --project src/TroLy.Bot
```

Nhắn `/start` cho bot để bắt đầu. Khi chạy thật trên máy chủ, dùng biến môi trường `Zalo__BotToken` và `Zalo__OwnerChatId` thay cho user-secrets.

## Dữ liệu và quyền riêng tư

**Tác giả không thu thập gì.** Phần mềm không có tracking hay telemetry, và không gửi dữ liệu về cho tác giả.

**Bot lưu những gì:**
- Ghi chú: nội dung và thời điểm tạo.
- Nhắc việc: nội dung, giờ nhắc, thời điểm tạo và thời điểm đã gửi.

**Lưu ở đâu:** một file SQLite trên chính máy chạy bot, tại `%LOCALAPPDATA%\TroLy\troly.db`. File này **không được mã hoá**, nên hãy bật mã hoá ổ đĩa (ví dụ BitLocker) và đừng lưu thông tin nhạy cảm như mật khẩu, số tài khoản hay số CCCD.

**Gửi đi đâu:** chỉ tới Zalo Bot API. Tin bạn gửi cho bot và câu bot trả lời đều đi qua máy chủ của Zalo. Bot không gửi dữ liệu cho bên nào khác.

**Log:** không ghi token, chat id, nội dung tin nhắn, ghi chú hay nhắc việc. Chỉ ghi loại sự kiện và số id.

**Xoá toàn bộ dữ liệu:** tắt bot, rồi xoá file `troly.db`.

## Giới hạn hiện tại

- Tin nhắn gửi cho bot **lúc bot đang tắt sẽ bị mất**, vì Zalo không giữ lại khi dùng long polling. Riêng nhắc việc thì không mất: chúng được gửi khi bot bật lại.
- Nhắc việc có thể trễ tối đa khoảng 30 giây.
- Gói miễn phí của Zalo Bot cho gửi 3.000 tin mỗi tháng. Mỗi câu trả lời và mỗi lần nhắc tính là một tin.
- Mỗi bot chỉ phục vụ một người (chủ bot).

## Lộ trình

Việc định kỳ và giấy tờ hết hạn, âm lịch và ngày giỗ, sổ quan hệ, bản tin buổi sáng, trang web quản lý, biểu tượng trên khay Windows. Chi tiết trong [PLAN.md](PLAN.md).

## Quá trình làm

Dự án dùng để ôn luyện và nâng cao kỹ năng .NET qua một sản phẩm dùng thật hằng ngày. Công việc chia thành từng buổi, mỗi buổi một tính năng: tự viết code, chạy thử trên điện thoại, review cuối buổi, rồi gộp vào `main` qua Pull Request. Ghi chép từng buổi (mục tiêu, các bước, lỗi gặp phải và cách sửa) nằm trong [docs/lessons](docs/lessons).

## Giấy phép

[MIT](LICENSE). Báo lỗ hổng bảo mật: xem [SECURITY.md](SECURITY.md).
