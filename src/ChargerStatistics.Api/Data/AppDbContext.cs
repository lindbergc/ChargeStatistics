using ChargerStatistics.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace ChargerStatistics.Api.Data
{
    public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
    {
        public DbSet<Installation> Installations => Set<Installation>();
        public DbSet<Charger> Chargers => Set<Charger>();
        public DbSet<DailyConsumption> DailyConsumptions => Set<DailyConsumption>();
        public DbSet<MonthlyCost> MonthlyCosts => Set<MonthlyCost>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Installation>()
                .HasIndex(x => x.ZaptecInstallationId)
                .IsUnique();

            modelBuilder.Entity<Charger>()
                .HasIndex(x => x.ZaptecChargerId)
                .IsUnique();

            modelBuilder.Entity<DailyConsumption>()
                .HasIndex(x => new { x.ChargerId, x.Date })
                .IsUnique();

            modelBuilder.Entity<DailyConsumption>()
                .Property(x => x.TotalKwh)
                .HasPrecision(18, 3);

            modelBuilder.Entity<MonthlyCost>()
                .HasIndex(x => new { x.InstallationId, x.Month })
                .IsUnique();

            modelBuilder.Entity<MonthlyCost>()
                .Property(x => x.NetworkTotalCost)
                .HasPrecision(18, 2);

            modelBuilder.Entity<MonthlyCost>()
                .Property(x => x.ElectricityTotalCost)
                .HasPrecision(18, 2);

            modelBuilder.Entity<MonthlyCost>()
                .Property(x => x.TotalConsumptionKwh)
                .HasPrecision(18, 3);
        }
    }
}
