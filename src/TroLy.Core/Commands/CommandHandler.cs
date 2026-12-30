using TroLy.Core.Notes;
using TroLy.Core.Reminders;
using TroLy.Core.Time;

namespace TroLy.Core.Commands;

public sealed class CommandHandler(INoteRepository notes, IReminderRepository reminders, TimeProvider clock)
{
    private const string HelpText =
        """
        Các lệnh:
        note <nội dung>: lưu ghi chú
        /ds: xem danh sách ghi chú
        /tim <từ khoá>: tìm ghi chú
        /xoa <số>: xoá ghi chú
        /nhac <giờ> <nội dung>: đặt nhắc việc. Giờ viết kiểu 15:30, 7h30, 30p hoặc 25/12 9h
        /nhac: xem các nhắc việc sắp tới
        /xoanhac <số>: huỷ nhắc việc
        /start: giới thiệu bot
        """;

    private const string StartText =
        """
        Xin chào! Mình là TroLy, một bot tự động, không phải người thật.

        Mình lưu những gì:
        - Nội dung ghi chú và nhắc việc bạn gửi, kèm thời điểm tạo và giờ nhắc.
        - Dữ liệu nằm trong một file trên máy chạy bot. Tin nhắn đi qua máy chủ của Zalo.

        Lưu ý: tin nhắn gửi lúc bot đang tắt sẽ bị mất, bot không nhận được. Nhắc việc đến hạn lúc bot tắt sẽ được gửi khi bot bật lại.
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
            "/nhac" => argument.Length == 0 ? await ListRemindersAsync(ct) : await AddReminderAsync(argument, ct),
            "/xoanhac" => await RemoveReminderAsync(argument, ct),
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

    private async Task<string> ListNotesAsync(CancellationToken ct)
    {
        var list = await notes.GetAllAsync(ct);

        if (list.Count == 0)
            return "Chưa có ghi chú nào!";

        return FormatNotes(list);
    }
    private async Task<string> SearchNotesAsync(string argument, CancellationToken ct)
    {
        var keyword = argument;
        if (keyword.Length == 0)
            return "Bạn chưa nhập từ khoá. Ví dụ: /tim sữa";

        var results = await notes.SearchAsync(keyword, ct);
        if (results.Count == 0)
            return "Không tìm thấy ghi chú nào!";

        return FormatNotes(results);
    }
    private async Task<string> RemoveNoteAsync(string argument, CancellationToken ct)
    {
        if (argument.Length == 0)
            return "Bạn chưa nhập số ghi chú. Ví dụ: /xoa 1";

        if (!int.TryParse(argument, out var id))
            return "Số ghi chú không hợp lệ. Ví dụ: /xoa 1";

        var removed = await notes.RemoveAsync(id, ct);

        if (!removed)
            return $"Không tìm thấy ghi chú #{id}";

        return $"Đã xoá ghi chú #{id}";
    }

    private async Task<string> AddReminderAsync(string argument, CancellationToken ct)
    {
        if (!ReminderTimeParser.TryParse(argument, clock.GetUtcNow(), VietnamTime.Zone, out var dueAt, out var text))
            return "Mình chưa hiểu giờ nhắc. Ví dụ: /nhac 15:30 gọi mẹ, /nhac 30p nấu cơm, /nhac 25/12 9h sinh nhật";

        var reminder = await reminders.AddAsync(text, dueAt, ct);
        return $"Đã đặt nhắc #{reminder.Id} lúc {VietnamTime.Format(reminder.DueAt)}: {reminder.Text}";
    }

    private async Task<string> ListRemindersAsync(CancellationToken ct)
    {
        var list = await reminders.GetPendingAsync(ct);

        if (list.Count == 0)
            return "Chưa có nhắc việc nào sắp tới.";

        return string.Join("\n", list.Select(r =>
            $"#{r.Id} {VietnamTime.Format(r.DueAt)} {r.Text}"));
    }

    private async Task<string> RemoveReminderAsync(string argument, CancellationToken ct)
    {
        if (argument.Length == 0)
            return "Cách dùng: /xoanhac <số>. Ví dụ: /xoanhac 2";

        if (!int.TryParse(argument, out var id))
            return "Cách dùng: /xoanhac <số>. Ví dụ: /xoanhac 2";

        var removed = await reminders.RemoveAsync(id, ct);

        if (!removed)
            return $"Không có nhắc việc #{id} đang chờ";

        return $"Đã huỷ nhắc #{id}";
    }

    private static string FormatNotes(IReadOnlyList<Note> list) =>
        string.Join("\n", list.Select(n => $"#{n.Id} {n.Text}"));
}