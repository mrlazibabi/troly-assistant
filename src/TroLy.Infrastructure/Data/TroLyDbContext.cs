using System;
using Microsoft.EntityFrameworkCore;
using TroLy.Core.Notes;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using TroLy.Core.Reminders;

namespace TroLy.Infrastructure.Data;

public class TroLyDbContext(DbContextOptions<TroLyDbContext> options) : DbContext(options)
{
    public DbSet<Note> Notes => Set<Note>();
    public DbSet<Reminder> Reminders => Set<Reminder>();
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.Entity<Note>(note =>
        {
            note.HasKey(n => n.Id);
            note.Property(n => n.Text).IsRequired().HasMaxLength(2000);
        });
        modelBuilder.Entity<Reminder>(reminder =>
        {
            reminder.HasKey(r => r.Id);
            reminder.Property(r => r.Text).IsRequired().HasMaxLength(2000);
            reminder.Property(r => r.DueAt).HasConversion<DateTimeOffsetToBinaryConverter>();
            reminder.Property(r => r.CreatedAt).HasConversion<DateTimeOffsetToBinaryConverter>();
            reminder.Property(r => r.SentAt).HasConversion<DateTimeOffsetToBinaryConverter>();
            reminder.HasIndex(r => r.DueAt);
        });
    }

}
