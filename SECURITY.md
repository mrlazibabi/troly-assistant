# Chính sách bảo mật

## Phiên bản được hỗ trợ

Đây là dự án cá nhân, chỉ bản phát hành mới nhất được sửa lỗi bảo mật.

## Báo lỗ hổng

**Đừng mở issue công khai** cho lỗ hổng bảo mật.

Hãy báo riêng qua GitHub: vào tab **Security** của repo, chọn **Report a vulnerability**. Nên kèm theo:

- Mô tả lỗ hổng và ảnh hưởng của nó
- Các bước để tái hiện
- Phiên bản hoặc commit bạn đã thử

Đây là dự án làm ngoài giờ học, nên phản hồi tuỳ thời gian rảnh và không có cam kết về thời hạn. Báo cáo nào cũng sẽ được đọc.

## Nếu bạn lỡ làm lộ token của chính mình

Token Zalo Bot cho phép bất kỳ ai cầm nó gửi tin dưới danh nghĩa bot của bạn, và đọc tin người dùng gửi cho bot.

1. **Tạo lại (reset) token ngay** trong trang quản lý bot của Zalo. Chỉ xoá token khỏi lịch sử Git là **chưa đủ**, vì ai đã clone hay lưu bản sao thì vẫn còn.
2. Cập nhật token mới bằng `dotnet user-secrets set "Zalo:BotToken" <token mới> --project src/TroLy.Bot` (hoặc biến môi trường `Zalo__BotToken` khi chạy thật).
3. Xoá các file log có thể chứa token.

## Những gì dự án đã làm để giảm rủi ro

- Token và chat id nằm trong user-secrets hoặc biến môi trường, không nằm trong repo.
- Log của `HttpClient` gọi Zalo bị tắt, vì token nằm trong đường dẫn URL.
- Log không ghi nội dung tin nhắn, ghi chú hay nhắc việc.
- Bot chỉ xử lý tin từ chủ bot (`Zalo:OwnerChatId`) và bỏ qua mọi người khác.
