using Microsoft.EntityFrameworkCore;
using TroLy.Core.Reminders;
using TroLy.Infrastructure.Data;

namespace TroLy.Infrastructure.Reminders;

public class EFReminderRepository(TroLyDbContext db) : IReminderRepository
{
    public async Task<Reminder> AddAsync(string text, DateTimeOffset dueAt, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(text))
            throw new ArgumentException("Reminder text cannot be empty.", nameof(text));

        var trimmedText = text.Trim();
        if (trimmedText.Length > 2000)
            throw new ArgumentException("Reminder text cannot exceed 2000 characters.", nameof(text));

        var reminder = new Reminder(0, trimmedText, dueAt.ToUniversalTime(), DateTimeOffset.UtcNow, null);
        db.Reminders.Add(reminder);
        await db.SaveChangesAsync(ct);
        return reminder;
    }

    public async Task<IReadOnlyList<Reminder>> GetPendingAsync(CancellationToken ct = default)
    {
        return await db.Reminders.AsNoTracking()
            .Where(r => r.SentAt == null)
            .OrderBy(r => r.DueAt)
            .ToListAsync(ct);
    }

    public async Task MarkSentAsync(int id, DateTimeOffset sentAt, CancellationToken ct = default)
    {
        await db.Reminders
            .Where(r => r.Id == id)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.SentAt, sentAt.ToUniversalTime()), ct);
    }

    public async Task<IReadOnlyList<Reminder>> GetDueAsync(DateTimeOffset now, CancellationToken ct = default)
    {
        return await db.Reminders.AsNoTracking()
            .Where(r => r.SentAt == null && r.DueAt <= now.ToUniversalTime())
            .OrderBy(r => r.DueAt)
            .ToListAsync(ct);
    }
    public async Task<bool> RemoveAsync(int id, CancellationToken ct = default)
{
    var deleted = await db.Reminders
        .Where(r => r.Id == id && r.SentAt == null)
        .ExecuteDeleteAsync(ct);

    return deleted > 0;
}
}