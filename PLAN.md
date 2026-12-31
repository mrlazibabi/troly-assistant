# Kế hoạch TroLy

Cập nhật lần cuối: 2026-12-30

## Mục tiêu

1. Có một trợ lý **dùng thật hằng ngày** qua Zalo.
2. **Học .NET bài bản**: tự viết code, hiểu từng dòng.
3. Có một **dự án mã nguồn mở** đủ tốt để đưa vào CV: README rõ ràng, có test, có CI, có bản phát hành.

## Phạm vi

**Làm trong v1:** ghi chú, nhắc việc, việc định kỳ và giấy tờ hết hạn, âm lịch và ngày giỗ, sổ quan hệ, bản tin buổi sáng, AI hiểu câu tự nhiên (tuỳ chọn), trang web quản lý, biểu tượng trên khay hệ thống Windows.

**Không làm:** quản lý chi tiêu (đã dùng MoMo), phục vụ nhiều người dùng hay bán như dịch vụ (SaaS), kênh Messenger.

**App riêng, làm sau v1:** học từ vựng mỗi ngày, kho mẫu văn bản và tin nhắn, đồ đạc và bảo hành, hỏi đáp tài liệu.
**Ý tưởng xa:** widget trên màn hình chính Android, làm bằng .NET MAUI.

## Lộ trình 14 buổi

| Buổi | Nội dung | Xong khi | Trạng thái |
|---|---|---|---|
| 0 | Chuẩn bị: tạo bot Zalo, solution, user-secrets, Git | `getMe` trả về ok, bot nhắn được cho bạn, có commit đầu tiên | ✅ 2026-12-05 |
| 1 | C# cơ bản: tạo `TroLy.Core` và một app console để thử | Thêm và xem được ghi chú trong bộ nhớ | ✅ 2026-12-05 (PR #1) |
| 2 | Lưu dữ liệu bằng EF Core + SQLite | Tắt app bật lại, dữ liệu vẫn còn | ✅ 2026-12-18 (PR #2) |
| 3 | Bot Zalo đầu tiên: HttpClient, long polling, che token khỏi log | Nhắn "hi", bot trả lời; log không có token | ✅ 2026-12-18 (PR #3) |
| 4 | Ghi chú qua Zalo, lệnh `/start` (báo đây là bot và bot lưu dữ liệu gì) | `note`, `/ds`, `/xoa` chạy được từ điện thoại | ✅ 2026-12-29 (PR #4) |
| 5 | Nhắc việc: BackgroundService, múi giờ | Bot nhắn lại đúng giờ. **Phát hành v0.1.0, công khai repo** | ✅ 2026-12-30 (PR #5, #6; v0.1.0; repo công khai) |
| 6 | Việc định kỳ và giấy tờ hết hạn; unit test (xUnit); GitHub Actions | Test chạy xanh trên GitHub | 🔄 Lần 1 xong 2026-12-31 (PR #7: 21 test, CI xanh, bảo vệ `main`); Lần 2 (định kỳ, giấy tờ) còn lại |
| 7 | Âm lịch và ngày giỗ | `/am` trả đúng ngày âm; test khớp ngày Tết của nhiều năm | ☐ |
| 8 | Sổ quan hệ: quan hệ nhiều bảng trong EF Core | Ghi lần gặp, bot nhắc khi lâu chưa liên lạc | ☐ |
| 9 | AI hiểu câu tự nhiên (tuỳ chọn, gắn nhãn `[AI]`) | "chiều mai 3h nhắc gọi anh Nam" tạo đúng lời nhắc | ☐ |
| 10 | Bản tin buổi sáng (Open-Meteo) và đếm hạn mức tin | 7h sáng nhận một tin gộp. **Phát hành v0.2.0** | ☐ |
| 11 | Trang web quản lý (Blazor); xuất và xoá toàn bộ dữ liệu | Xem, sửa, xoá trên trình duyệt; tải về được một file chứa toàn bộ dữ liệu, xoá sạch được bằng một lệnh | ☐ |
| 12 | Chạy 24/7: Windows Service hoặc Docker; log; sao lưu | Bot tự chạy khi bật máy, có bản sao lưu hằng ngày | ☐ |
| 13 | Biểu tượng trên khay hệ thống Windows | Bấm vào thấy việc hôm nay và ngày âm, có thông báo Windows. **Phát hành v1.0.0** | ☐ |

## Việc phải xong trước khi công khai repo (cuối buổi 5) ✅ công khai ngày 2026-12-30

- [x] `LICENSE`: giấy phép MIT, ghi tên bạn và năm 2026
- [x] `README.md`: giới thiệu, ảnh hoặc GIF demo, cách cài, cách cấu hình secret, dữ liệu lưu ở đâu và gửi đi đâu
- [x] README ghi rõ: dự án không liên kết với Zalo hay VNG; người tự chạy phải tự chấp nhận điều khoản của Zalo Bot (và của Anthropic nếu bật AI)
- [x] README có mục **Dữ liệu và quyền riêng tư**: tác giả không thu thập gì; dữ liệu nằm trong file SQLite trên máy người dùng; liệt kê chính xác dữ liệu nào gửi tới Zalo, Anthropic (nếu bật AI), Open-Meteo; khuyên bật mã hoá ổ đĩa (BitLocker). **Khi thêm AI (buổi 9) và thời tiết (buổi 10) phải bổ sung mục này và câu về điều khoản Anthropic**
- [x] README không có tuyên bố không chứng minh được (ví dụ "an toàn tuyệt đối", "chính thức")
- [x] Xem lại tên repo `ZL_Assistant` → đã đổi thành `troly-assistant` (2026-12-30)
- [x] `SECURITY.md`: cách báo lỗ hổng; phải làm gì khi lộ token
- [x] `.gitignore` có thêm: `*.db`, `*.db-shm`, `*.db-wal`, `.env`, `*.local.json`
- [x] `appsettings.json` chỉ chứa giá trị rỗng
- [x] Quét toàn bộ lịch sử Git để chắc không có secret (gitleaks 8.30.1: `no leaks found`; tìm chính token và chat id: không có, có đối chứng)
- [x] Đọc log khi chạy, chắc chắn không có token (buổi 3, 4, 5, có đối chứng)
- [x] Trên GitHub: bật secret scanning, push protection, Dependabot alerts và private vulnerability reporting

## Nhật ký quyết định

| Ngày | Quyết định | Lý do |
|---|---|---|
| 2026-12-03 | Kênh là Zalo Bot, không phải Messenger hay Telegram | Messenger chỉ cho bot nhắn trong 24 giờ; bạn không dùng Telegram |
| 2026-12-03 | Dùng .NET 10, EF Core, SQLite | Theo đúng ngành học; SQLite không cần máy chủ |
| 2026-12-03 | Bỏ phần chi tiêu | Đã có MoMo |
| 2026-12-03 | Tự viết code, Claude chỉ hướng dẫn | Để học và để phỏng vấn giải thích được |
| 2026-12-03 | Giấy phép MIT | Đơn giản, phổ biến, hợp để đưa vào CV |
| 2026-12-03 | Khi phát triển dùng long polling (`getUpdates`) | Không cần địa chỉ HTTPS công khai |
| 2026-12-03 | Tên dự án không chứa chữ "Zalo" | Điều khoản Zalo Bot cấm dùng tên thương mại khi chưa được phép bằng văn bản |
| 2026-12-03 | Để repo riêng tư đến hết buổi 5 | Lúc đó mới có thứ chạy được để khoe, và đã quen cách giữ secret |
| 2026-12-03 | Widget: biểu tượng trên khay Windows (buổi 13); widget Android để xa | Bạn dùng Android; khay Windows làm được bằng .NET và dễ nhất |
| 2026-12-05 | Repo GitHub tên `ZL_Assistant`, để riêng tư; bot tên "Bot zlAssistant", gói Basic (miễn phí) | Tên không chứa chữ "Zalo"; gói Basic đủ để học và dùng cá nhân |
| 2026-12-05 | Token và chat id cất trong user-secrets (`Zalo:BotToken`, `Zalo:OwnerChatId`) | Nằm ngoài repo, không lọt lên GitHub |
| 2026-12-05 | Mỗi buổi làm trên một nhánh `feat/...`, gộp vào `main` qua Pull Request | Tập quy trình làm việc nhóm; lịch sử rõ ràng |
| 2026-12-05 | Tìm ghi chú không phân biệt hoa thường và dấu tiếng Việt | Gõ "sua" vẫn tìm ra "sữa"; hàm bỏ dấu sẽ tách ra để dùng chung ở buổi 8 |
| 2026-12-05 | Dự án phi thương mại, tự host, không tài khoản, không thanh toán, không theo dõi người dùng | Phần lớn nghĩa vụ pháp lý của app kinh doanh (thanh toán, hoàn tiền, thuế, thành lập công ty, giấy phép, cookie banner) chưa áp dụng. **Nếu sau này thu tiền hoặc chạy bot phục vụ người khác thì phải rà lại toàn bộ** |
| 2026-12-05 | Có chức năng xuất và xoá toàn bộ dữ liệu (buổi 11) | Tôn trọng quyền của chủ thể dữ liệu theo Luật BVDLCN; đặc biệt cần cho sổ quan hệ (dữ liệu về người khác) |
| 2026-12-15 | Giữ kế hoạch nhắc việc chủ động qua Zalo Bot | Thí nghiệm cho thấy bot tự nhắn được sau 10 ngày im lặng; không cần phương án dự phòng |
| 2026-12-15 | Thêm project `TroLy.Infrastructure` (EF Core, SQLite); Core chỉ có interface `INoteRepository` | Lõi không đụng IO; đổi cách lưu trữ không phải sửa lõi |
| 2026-12-15 | File dữ liệu đặt ở `%LOCALAPPDATA%\TroLy\troly.db`, ngoài thư mục repo | Không thể lỡ commit dữ liệu cá nhân; `.gitignore` là lớp bảo vệ thứ hai |
| 2026-12-16 | Ở lại .NET 10 (LTS) với EF Core và `dotnet-ef` bản 10.0.x, không lên .NET 11 | .NET 10 được hỗ trợ 3 năm; .NET 11 là STS. EF Core 11 chỉ chạy trên .NET 11 |
| 2026-12-18 | Tự viết client Zalo bằng typed `HttpClient` (`IHttpClientFactory`), không dùng thư viện bên thứ ba | API chỉ có vài lệnh; tự viết để học và để kiểm soát việc che token |
| 2026-12-18 | Chặn token khỏi log bằng 2 lớp: mức log Warning trong cấu hình và `RemoveAllLoggers()` trong code; kiểm tra bằng cách tìm chính giá trị token trong log | Một lần chạy thử, câu báo lỗi exception đã in phần đầu token (đường dẫn thiếu `./`). Chỉ hạ mức log là không đủ |
| 2026-12-29 | Xử lý lệnh nằm trong Core (`CommandHandler`: chuỗi vào, chuỗi ra); Bot và Cli dùng chung | Đổi hay thêm kênh không phải viết lại logic; test được mà không cần Zalo (buổi 6) |
| 2026-12-29 | Lệnh ghi chú là `note` (không có `/`); các lệnh khác có `/`; không phân biệt hoa thường | `note` dùng nhiều nhất, gõ `/` trên điện thoại mất công; bàn phím hay tự viết hoa chữ đầu |
| 2026-12-29 | Id ghi chú không dùng lại (SQLite `AUTOINCREMENT`), số bị nhảy là bình thường | Dùng lại id thì `/xoa` theo tin `/ds` cũ hoặc nhắc việc có thể trỏ nhầm ghi chú |
| 2026-12-30 | Nhắc việc đọc giờ theo cú pháp cố định (`30p`, `15:30`, `7h30`, `9h`, `25/12 9h`), không dùng AI | Chạy chắc chắn, test được; câu tự nhiên để buổi 9 (AI, tuỳ chọn) |
| 2026-12-30 | `ReminderWorker` gửi tin trước rồi mới đánh dấu đã gửi; kiểm tra mỗi 30 giây | Nếu app chết giữa chừng thì trùng một tin, còn hơn mất nhắc; trễ tối đa 30 giây là chấp nhận được |
| 2026-12-30 | Nhắc đã gửi được giữ lại làm lịch sử, `/xoanhac` chỉ huỷ nhắc chưa gửi | Không mất dấu những gì đã nhắc; buổi 11 có chức năng xoá toàn bộ dữ liệu |
| 2026-12-30 | Mọi lần kiểm tra log phải có đối chứng (một chuỗi chắc chắn có trong log) | Lần đầu kiểm tra ở buổi 5 ra `False` vì dòng log chưa kịp ghi vào file; `False` không có đối chứng thì không chứng minh được gì |
| 2026-12-30 | Đổi tên repo `ZL_Assistant` thành `troly-assistant` trước khi công khai | "ZL" dễ bị hiểu là viết tắt của Zalo; tên mới trung tính và rõ nghĩa với người đọc CV |
| 2026-12-30 | Commit từ nay dùng email noreply của GitHub, bật chặn push lộ email; không viết lại lịch sử cũ (commit cũ vẫn có Gmail) | Tránh spam khi repo công khai; viết lại lịch sử phải force-push và làm hỏng liên kết của các PR cũ |
| 2026-12-30 | README viết tiếng Việt, có một đoạn tóm tắt tiếng Anh ở đầu | Người dùng bot là người Việt; nhà tuyển dụng nước ngoài vẫn hiểu nhanh dự án làm gì |
| 2026-12-31 | Buổi 6 viết unit test trước, việc định kỳ và giấy tờ sau | Có test giữ chức năng cũ trước khi sửa parser và `ReminderWorker` |
| 2026-12-31 | Test dùng đồ giả tự viết (`List` trong bộ nhớ, `FixedTimeProvider`), không thêm thư viện mock hay `Microsoft.Extensions.TimeProvider.Testing` | Vài dòng code, dễ đọc, không thêm package |
| 2026-12-31 | Bảo vệ `main` bằng ruleset: bắt buộc PR và check `build-test` xanh, chặn force push và xoá, không ai bypass kể cả chủ repo | Repo công khai; code có test đỏ không vào được `main`; giữ thói quen đi qua PR |

## Câu hỏi mở

- [x] Zalo Bot có tự nhắn được cho bạn sau hơn 24 giờ im lặng không? → **Có.** Ngày 2026-12-15, sau 10 ngày không nhắn cho bot, `sendMessage` vẫn tới được Zalo
- [x] Tin nhắn gửi cho bot *trước khi* gọi `getUpdates` có được Zalo giữ lại không? → **Không.** Ngày 2026-12-18, nhắn bot rồi đợi khoảng 1 phút mới gọi `getUpdates`: nhận về `ok=false, error_code=408`. Tin gửi lúc không có ai đang chờ (bot tắt) sẽ mất. Ngoài ra, khi không có tin, Zalo trả lỗi trong JSON chứ không ném lỗi HTTP
- [x] SQLite lưu `DateTimeOffset` dạng chữ nên không so sánh hay sắp xếp được trong truy vấn → **Dùng `DateTimeOffsetToBinaryConverter` cho các cột thời gian của `Reminder`** (lưu INTEGER, so sánh và sắp xếp được trong SQL). `Notes.CreatedAt` giữ TEXT vì chỉ sắp xếp ghi chú theo Id; đổi kiểu cột đang có dữ liệu thì phải chuyển đổi dữ liệu (2026-12-29)
- [ ] 3.000 tin mỗi tháng có đủ dùng không? Gói Pro 129.000đ/tháng đang "sắp ra mắt", chưa rõ hạn mức
- [ ] Code âm lịch của Hồ Ngọc Đức dùng giấy phép gì? → kiểm tra ở buổi 7
- [ ] Luật Bảo vệ dữ liệu cá nhân (91/2025/QH15) có miễn trừ cho mục đích cá nhân, gia đình không? Gửi dữ liệu sổ quan hệ sang Claude API (ra nước ngoài) cần lưu ý gì? → tra ở buổi 8 và 9
- [ ] Buổi 9 dùng model Claude nào? (dự kiến Haiku 5.5 vì rẻ; bạn quyết định)
- [x] Tên cuối cùng của repo trên GitHub? → `ZL_Assistant` (2026-12-05), đổi thành `troly-assistant` (2026-12-30)

## Rủi ro

| Rủi ro | Cách giảm |
|---|---|
| Zalo đổi điều khoản hoặc khoá bot không báo trước | Lõi tách khỏi kênh Zalo; sao lưu dữ liệu |
| Hết hạn mức tin trong tháng | Gộp tin, đếm số tin đã gửi, cảnh báo khi dùng tới 80% |
| Tin nhắn gửi lúc bot tắt bị mất (Zalo không giữ lại khi dùng `getUpdates`) | Chạy bot 24/7 (buổi 12); `/start` và README nói rõ điều này; cân nhắc webhook khi có máy chủ |
| Lộ token hoặc API key | Dùng user-secrets, kiểm tra log, reset ngay khi lộ |
| Mất máy hoặc lộ file `.db` (chứa ghi chú, thông tin người quen) | Khuyên bật BitLocker; sao lưu có mã hoá (buổi 12); không lưu dữ liệu nhạy cảm như số CCCD, mật khẩu |
| Học bị đứt quãng | Mỗi buổi kết thúc bằng thứ chạy được và một commit |
