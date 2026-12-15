using System;

namespace TroLy.Core.Notes;

public record Note(int Id, string Text, DateTimeOffset CreatedAt);