using System.Globalization;
using System.Text;
using TroLy.Core.Text;

namespace TroLy.Core.Notes;


public class NoteBook
{
    private readonly List<Note> _notes = new();
    private int _nextId = 1;

    public Note Add(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            throw new ArgumentException("Note text must not be empty!", nameof(text));

        var note = new Note(_nextId++, text.Trim(), DateTimeOffset.UtcNow);
        _notes.Add(note);
        return note;
    }

    public IReadOnlyList<Note> GetAll() => _notes.AsReadOnly();

    public bool Remove(int id) => _notes.RemoveAll(n => n.Id == id) > 0;
    public IReadOnlyList<Note> Search(string keyword)
    {
        if (string.IsNullOrWhiteSpace(keyword))
            throw new ArgumentException("Keyword must not be empty!", nameof(keyword));

        string normalizedKeyword = VietnameseText.RemoveDiacritics(keyword).ToLowerInvariant();

        return _notes.Where(n =>  VietnameseText.RemoveDiacritics(n.Text).ToLowerInvariant().Contains(normalizedKeyword)).ToList();
    }
    
}