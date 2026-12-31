using TroLy.Core.Notes;

namespace TroLy.Core.Tests.Fakes;

internal sealed class FakeNoteRepository : INoteRepository
{
    private int _nextId = 1;

    public List<Note> Items { get; } = [];

    public Task<Note> AddAsync(string text, CancellationToken ct = default)
    {
        var note = new Note(_nextId++, text, DateTimeOffset.UnixEpoch);
        Items.Add(note);
        return Task.FromResult(note);
    }

    public Task<IReadOnlyList<Note>> GetAllAsync(CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Note>>(Items);

    public Task<bool> RemoveAsync(int id, CancellationToken ct = default) =>
        Task.FromResult(Items.RemoveAll(n => n.Id == id) > 0);

    public Task<IReadOnlyList<Note>> SearchAsync(string keyword, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Note>>(Items.Where(n => n.Text.Contains(keyword)).ToList());
}
