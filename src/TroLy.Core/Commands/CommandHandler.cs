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

    private static string FormatNotes(IReadOnlyList<Note> list) =>
        string.Join("\n", list.Select(n => $"#{n.Id} {n.Text}"));
}