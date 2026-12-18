using System;
using Microsoft.EntityFrameworkCore;
using TroLy.Core.Notes;

namespace TroLy.Infrastructure.Data;

public class TroLyDbContext(DbContextOptions<TroLyDbContext> options) : DbContext(options)
{
    public DbSet<Note> Notes => Set<Note>();
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.Entity<Note>(note =>
        {
            note.HasKey(n => n.Id);
            note.Property(n => n.Text).IsRequired().HasMaxLength(2000);

        });
    }

}
