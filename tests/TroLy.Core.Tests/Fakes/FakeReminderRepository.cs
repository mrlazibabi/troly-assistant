using TroLy.Core.Reminders;

namespace TroLy.Core.Tests.Fakes;

internal sealed class FakeReminderRepository : IReminderRepository
{
    private int _nextId = 1;

    public List<Reminder> Items { get; } = [];

    public Task<Reminder> AddAsync(string text, DateTimeOffset dueAt, CancellationToken ct = default)
    {
        var reminder = new Reminder(_nextId++, text, dueAt, DateTimeOffset.UnixEpoch, null);
        Items.Add(reminder);
        return Task.FromResult(reminder);
    }

    public Task<IReadOnlyList<Reminder>> GetPendingAsync(CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Reminder>>(
            Items.Where(r => r.SentAt == null).OrderBy(r => r.DueAt).ToList());

    public Task<IReadOnlyList<Reminder>> GetDueAsync(DateTimeOffset now, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Reminder>>(
            Items.Where(r => r.SentAt == null && r.DueAt <= now).ToList());

    public Task MarkSentAsync(int id, DateTimeOffset sentAt, CancellationToken ct = default)
    {
        var index = Items.FindIndex(r => r.Id == id);
        if (index >= 0)
            Items[index] = Items[index] with { SentAt = sentAt };
        return Task.CompletedTask;
    }

    public Task<bool> RemoveAsync(int id, CancellationToken ct = default) =>
        Task.FromResult(Items.RemoveAll(r => r.Id == id && r.SentAt == null) > 0);
}
