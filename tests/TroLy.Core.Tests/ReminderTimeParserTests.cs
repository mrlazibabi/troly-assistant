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

    [Fact]
    public void LeapDay_UsesYearFromNow()
    {
        // Arrange: Now là ngày 31/12/2026
        string input = "29/2 9h sinh nhật";

        // Act
        var ok = ReminderTimeParser.TryParse(
            input,
            Now,
            VietnamTime.Zone,
            out var dueAt,
            out var text);

        // Assert
        Assert.True(ok);
        Assert.Equal(Vn(2028, 2, 29, 9, 0), dueAt);
        Assert.Equal("sinh nhật", text);
    }
}
