using System;

namespace TroLy.Core.Reminders;

public record Reminder(int Id, string Text, DateTimeOffset DueAt, DateTimeOffset CreatedAt, DateTimeOffset? SentAt);
