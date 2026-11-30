using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Track3.Data.Models;

namespace Track3.Data;

public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
{
    public DbSet<RestaurantTable> RestaurantTables => Set<RestaurantTable>();
    public DbSet<Reservation> Reservations => Set<Reservation>();

    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options)
    {
    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<RestaurantTable>().HasKey(table => table.Number);
        builder.Entity<RestaurantTable>().Property(table => table.Number).ValueGeneratedNever();
        builder.Entity<RestaurantTable>().HasData(
            new RestaurantTable { Number = 1, Seats = 2 },
            new RestaurantTable { Number = 2, Seats = 2 },
            new RestaurantTable { Number = 3, Seats = 4 },
            new RestaurantTable { Number = 4, Seats = 6 });

        builder.Entity<Reservation>()
            .HasOne(reservation => reservation.Table)
            .WithMany()
            .HasForeignKey(reservation => reservation.TableNumber)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Entity<Reservation>()
            .HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(reservation => reservation.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Entity<Reservation>()
            .OwnsOne(reservation => reservation.Customer, customer =>
            {
                customer.Property(value => value.Name).HasMaxLength(100).IsRequired();
            });

        builder.Entity<Reservation>().Navigation(reservation => reservation.Customer).IsRequired();
        builder.Entity<Reservation>()
            .HasIndex(reservation => new { reservation.TableNumber, reservation.Time })
            .IsUnique();

        builder.Entity<Reservation>().Property(r => r.DurationMinutes).HasDefaultValue(60);
    }
}
