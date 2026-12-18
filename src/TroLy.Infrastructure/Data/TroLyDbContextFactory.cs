using System;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace TroLy.Infrastructure.Data;

public class TroLyDbContextFactory : IDesignTimeDbContextFactory<TroLyDbContext>
{
    public TroLyDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<TroLyDbContext>()
            .UseSqlite(DbPaths.DefaultConnectionString())
            .Options;
        return new TroLyDbContext(options);

    }
}
