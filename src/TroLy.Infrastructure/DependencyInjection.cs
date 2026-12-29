using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TroLy.Core.Notes;
using TroLy.Infrastructure.Data;
using TroLy.Infrastructure.Notes;

namespace TroLy.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services)
    {
        services.AddDbContext<TroLyDbContext>(options =>
            options.UseSqlite(DbPaths.DefaultConnectionString()));
        services.AddScoped<INoteRepository, EFNoteRepository>();
        return services;
    }
}