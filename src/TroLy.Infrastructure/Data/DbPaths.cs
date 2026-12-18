using System;

namespace TroLy.Infrastructure.Data;

public static class DbPaths
{
    public static string DefaultConnectionString()
    {
        var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TroLy");
        Directory.CreateDirectory(folder);
        return $"Data Source={Path.Combine(folder, "troly.db")}";
    }
}
