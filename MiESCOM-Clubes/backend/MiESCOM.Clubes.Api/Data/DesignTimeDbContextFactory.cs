using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace MiESCOM.Clubes.Api.Data;

/// <summary>Permite generar migraciones de EF Core sin conexión activa a MySQL.</summary>
public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<ClubesDbContext>
{
    public ClubesDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<ClubesDbContext>()
            .UseMySQL("server=localhost;database=miescom_clubes;user=miescom_clubes;password=solo-para-migraciones")
            .UseSnakeCaseNamingConvention()
            .Options;

        return new ClubesDbContext(options);
    }
}
