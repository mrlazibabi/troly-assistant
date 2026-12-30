using System;

namespace TroLy.Core.Reminders;

public interface IReminderRepository
{
    Task<Reminder> AddAsync(string text, DateTimeOffset dueAt, CancellationToken ct = default);
    Task<IReadOnlyList<Reminder>> GetPendingAsync(CancellationToken ct = default);
    Task<IReadOnlyList<Reminder>> GetDueAsync(DateTimeOffset now, CancellationToken ct = default);
    Task MarkSentAsync(int id, DateTimeOffset sentAt, CancellationToken ct = default);
    Task<bool> RemoveAsync(int id, CancellationToken ct = default);
}
