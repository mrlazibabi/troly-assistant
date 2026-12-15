using System;

namespace TroLy.Core.Notes;

public interface INoteRepository
{
    Task<Note> AddAsync(string text, CancellationToken ct = default);
    Task<IReadOnlyList<Note>> GetAllAsync(CancellationToken ct = default);
    Task<bool> RemoveAsync(int id, CancellationToken ct = default);
    Task<IReadOnlyList<Note>> SearchAsync(string keyword, CancellationToken ct = default);
}
