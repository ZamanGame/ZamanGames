using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace ZamanGames.Database;

/// <summary>Design-time factory so migrations can be created without the WPF shell.</summary>
public sealed class ZamanDbContextFactory : IDesignTimeDbContextFactory<ZamanDbContext>
{
    public ZamanDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<ZamanDbContext>()
            .UseSqlite("Data Source=zamangames-design.db")
            .Options;
        return new ZamanDbContext(options);
    }
}
