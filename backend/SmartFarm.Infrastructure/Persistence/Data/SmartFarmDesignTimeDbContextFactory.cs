using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace SmartFarm.Infrastructure.Persistence.Data;

/// <summary>Migration scaffolding model only: loopback port 1 intentionally has no SQL listener, so database commands fail closed.</summary>
public sealed class SmartFarmDesignTimeDbContextFactory : IDesignTimeDbContextFactory<SmartFarmDbContext>
{
    public SmartFarmDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<SmartFarmDbContext>()
            .UseSqlServer("Server=127.0.0.1,1;Database=PlantDoctorModelOnly;Integrated Security=true;TrustServerCertificate=true;Encrypt=false;Connect Timeout=1")
            .Options;
        return new SmartFarmDbContext(options);
    }
}
