using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace ExtendFile.Noctua.Infrastructure.Context;

/// <summary>Usada apenas pelo <c>dotnet ef</c> para gerar migrations.</summary>
public class AppDbContextDesignTimeFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite("Data Source=noctua-design-time.db")
            .Options;

        return new AppDbContext(options);
    }
}
