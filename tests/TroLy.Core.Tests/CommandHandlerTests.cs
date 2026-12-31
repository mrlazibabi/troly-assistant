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
