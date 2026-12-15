using System;
using Microsoft.EntityFrameworkCore;
using TroLy.Core.Notes;
using TroLy.Core.Text;
using TroLy.Infrastructure.Data;

namespace TroLy.Infrastructure.Notes;

public class EFNoteRepository(TroLyDbContext db) : INoteRepository
{
    public async Task<Note> AddAsync(string text, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            throw new ArgumentException("Note text cannot be empty.", nameof(text));
        }

        var trimmedText = text.Trim();
        if (trimmedText.Length > 2000)
        {
            throw new ArgumentException("Note text cannot exceed 2000 characters.", nameof(text));
        }

        var note = new Note(0, trimmedText, DateTimeOffset.UtcNow);
        db.Notes.Add(note);
        await db.SaveChangesAsync(ct);
        return note;
    }

    public async Task<IReadOnlyList<Note>> GetAllAsync(CancellationToken ct = default)
    {
        return await db.Notes.AsNoTracking().OrderBy(n => n.Id).ToListAsync(ct);
    }

    public async Task<bool> RemoveAsync(int id, CancellationToken ct = default)
    {
        var deletedCount = await db.Notes.Where(n => n.Id == id).ExecuteDeleteAsync(ct);
        return deletedCount > 0;
    }

    public async Task<IReadOnlyList<Note>> SearchAsync(string keyword, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(keyword))
        {
            throw new ArgumentException("Keyword cannot be empty.", nameof(keyword));
        }


        string normalizedKeyword = VietnameseText.RemoveDiacritics(keyword).ToLowerInvariant();
        var all = await GetAllAsync(ct);
        var filtered = all.Where(n => VietnameseText.RemoveDiacritics(n.Text).ToLowerInvariant().Contains(normalizedKeyword)).ToList();
        return filtered;
    }
}
