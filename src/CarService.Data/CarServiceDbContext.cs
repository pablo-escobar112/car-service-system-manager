using CarService.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace CarService.Data;

public class CarServiceDbContext(DbContextOptions<CarServiceDbContext> options) : DbContext(options)
{
    public DbSet<UserAccount> Users => Set<UserAccount>();
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Vehicle> Vehicles => Set<Vehicle>();
    public DbSet<Part> Parts => Set<Part>();
    public DbSet<ServiceOrder> Orders => Set<ServiceOrder>();
    public DbSet<WorkItem> WorkItems => Set<WorkItem>();
    public DbSet<OrderPart> OrderParts => Set<OrderPart>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<UserAccount>(e =>
        {
            e.ToTable("users");
            e.HasKey(x => x.Id);
            e.Property(x => x.Login).HasMaxLength(64).IsRequired();
            e.Property(x => x.FullName).HasMaxLength(128).IsRequired();
            e.Property(x => x.PasswordHash).HasMaxLength(256).IsRequired();
            e.HasIndex(x => x.Login).IsUnique();
        });

        modelBuilder.Entity<Customer>(e =>
        {
            e.ToTable("customers");
            e.HasKey(x => x.Id);
            e.Property(x => x.FullName).HasMaxLength(128).IsRequired();
            e.Property(x => x.Phone).HasMaxLength(32).IsRequired();
            e.Property(x => x.Email).HasMaxLength(128);
        });

        modelBuilder.Entity<Vehicle>(e =>
        {
            e.ToTable("vehicles");
            e.HasKey(x => x.Id);
            e.Property(x => x.Make).HasMaxLength(64).IsRequired();
            e.Property(x => x.Model).HasMaxLength(64).IsRequired();
            e.Property(x => x.RegistrationNumber).HasMaxLength(16).IsRequired();
            e.HasIndex(x => x.RegistrationNumber).IsUnique();
            e.HasOne(x => x.Customer).WithMany(x => x.Vehicles).HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Part>(e =>
        {
            e.ToTable("parts");
            e.HasKey(x => x.Id);
            e.Property(x => x.Article).HasMaxLength(32).IsRequired();
            e.Property(x => x.Name).HasMaxLength(128).IsRequired();
            e.Property(x => x.Price).HasPrecision(12, 2);
            e.Property(x => x.Version).IsRowVersion();
            e.HasIndex(x => x.Article).IsUnique();
            e.ToTable(t => t.HasCheckConstraint("CK_parts_stock_non_negative", "\"Stock\" >= 0"));
        });

        modelBuilder.Entity<ServiceOrder>(e =>
        {
            e.ToTable("orders");
            e.HasKey(x => x.Id);
            e.Property(x => x.Number).UseIdentityByDefaultColumn();
            e.HasIndex(x => x.Number).IsUnique();
            e.Property(x => x.ProblemDescription).HasMaxLength(1000).IsRequired();
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
            e.Property(x => x.Version).IsRowVersion();
            e.HasOne(x => x.Customer).WithMany(x => x.Orders).HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Vehicle).WithMany(x => x.Orders).HasForeignKey(x => x.VehicleId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.Status);
        });

        modelBuilder.Entity<WorkItem>(e =>
        {
            e.ToTable("work_items");
            e.HasKey(x => x.Id);
            e.Property(x => x.Name).HasMaxLength(128).IsRequired();
            e.Property(x => x.Description).HasMaxLength(500);
            e.Property(x => x.Price).HasPrecision(12, 2);
            e.HasOne(x => x.Order).WithMany(x => x.Works).HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<OrderPart>(e =>
        {
            e.ToTable("order_parts");
            e.HasKey(x => x.Id);
            e.Property(x => x.UnitPrice).HasPrecision(12, 2);
            e.HasOne(x => x.Order).WithMany(x => x.Parts).HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Part).WithMany().HasForeignKey(x => x.PartId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}
