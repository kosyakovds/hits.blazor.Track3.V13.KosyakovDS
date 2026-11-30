using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Track3.Data.Interfaces;
using Track3.Data.Models;

namespace Track3.Data.Services;

public class SqlBookingService : IBookingService
{
    private readonly IDbContextFactory<ApplicationDbContext> _contextFactory;

    public event Action? ReservationsChanged;

    public SqlBookingService(IDbContextFactory<ApplicationDbContext> contextFactory)
    {
        _contextFactory = contextFactory;
    }

    public async Task<List<RestaurantTable>> GetTablesAsync()
    {
        await using var db = await _contextFactory.CreateDbContextAsync();
        return await db.RestaurantTables.AsNoTracking().OrderBy(table => table.Number).ToListAsync();
    }

    public async Task<List<int>> GetReservedTableNumbersAsync(DateTime time)
    {
        if (!IsFutureTime(time))
            return new List<int>();

        await using var db = await _contextFactory.CreateDbContextAsync();
        return await OverlappingReservations(db, time, Reservation.StepMinutes)
            .Select(reservation => reservation.TableNumber)
            .Distinct()
            .ToListAsync();
    }

    public async Task<List<Reservation>> GetReservationsAsync(string userId)
    {
        await using var db = await _contextFactory.CreateDbContextAsync();
        List<Reservation> reservations = await db.Reservations.AsNoTracking()
            .Where(reservation => reservation.UserId == userId)
            .Include(reservation => reservation.Table)
            .ToListAsync();

        return reservations
            .OrderBy(r => r.Time.AddMinutes(r.DurationMinutes) <= DateTime.Now)
            .ThenByDescending(r => r.Time)
            .ToList();
    }

    public async Task<Reservation?> GetReservationAsync(int id, string userId)
    {
        await using var db = await _contextFactory.CreateDbContextAsync();
        return await db.Reservations.AsNoTracking()
            .SingleOrDefaultAsync(reservation => reservation.Id == id && reservation.UserId == userId);
    }

    public async Task<BookingSaveResult> SaveAsync(int? id, int tableNumber, string name, DateTime time, int durationMinutes, string userId)
    {
        name = name.Trim();

        if (name.Length == 0 || name.Length > 100 || !IsFutureTime(time) || !IsValidSlot(time, durationMinutes))
            return BookingSaveResult.Invalid;

        for (int attempt = 0; attempt < 3; attempt++)
        {
            BookingSaveResult result;
            try
            {
                result = await SaveReservationAsync(id, tableNumber, name, time, durationMinutes, userId);
            }
            catch (Exception error) when (error is SqlException { Number: 1205 } ||
                                          error.InnerException is SqlException { Number: 1205 })
            {
                continue;
            }
            catch (DbUpdateException error) when (error.InnerException is SqlException { Number: 2601 or 2627 })
            {
                return BookingSaveResult.Conflict;
            }

            if (result == BookingSaveResult.Saved)
                ReservationsChanged?.Invoke();

            return result;
        }

        return BookingSaveResult.TryAgain;
    }

    public async Task<bool> CancelAsync(int id, string userId)
    {
        await using var db = await _contextFactory.CreateDbContextAsync();
        DateTime now = DateTime.Now;
        int count = await db.Reservations
            .Where(reservation => reservation.Id == id && reservation.UserId == userId && reservation.Time > now)
            .ExecuteDeleteAsync();

        if (count > 0)
            ReservationsChanged?.Invoke();

        return count > 0;
    }

    private async Task<BookingSaveResult> SaveReservationAsync(int? id, int tableNumber, string name, DateTime time, int durationMinutes, string userId)
    {
        await using var db = await _contextFactory.CreateDbContextAsync();
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);

        Reservation? reservation = null;
        if (id.HasValue)
        {
            reservation = await db.Reservations
                .SingleOrDefaultAsync(value => value.Id == id.Value && value.UserId == userId);

            if (reservation == null)
                return BookingSaveResult.NotFound;

            if (reservation.Time <= DateTime.Now)
                return BookingSaveResult.Invalid;
        }

        if (!await db.RestaurantTables.AnyAsync(table => table.Number == tableNumber))
            return BookingSaveResult.NotFound;

        int currentId = id.GetValueOrDefault();
        bool occupied = await OverlappingReservations(db, time, durationMinutes)
    .AnyAsync(value => value.TableNumber == tableNumber && value.Id != currentId);

        if (occupied)
            return BookingSaveResult.Conflict;

        if (!IsFutureTime(time))
            return BookingSaveResult.Invalid;

        if (reservation == null)
        {
            reservation = new Reservation { UserId = userId };
            db.Reservations.Add(reservation);
        }

        reservation.TableNumber = tableNumber;
        reservation.Customer.Name = name;
        reservation.Time = time;
        reservation.DurationMinutes = durationMinutes;

        await db.SaveChangesAsync();
        await transaction.CommitAsync();

        return BookingSaveResult.Saved;
    }

    private static bool IsFutureTime(DateTime time)
    {
        return time > DateTime.Now && time <= DateTime.MaxValue.AddMinutes(-Reservation.MaxDurationMinutes);
    }

    private static bool IsValidSlot(DateTime time, int durationMinutes)
    {
        bool timeOk = time.Ticks % TimeSpan.TicksPerMinute == 0 && time.Minute % Reservation.StepMinutes == 0;
        bool durationOk = durationMinutes >= Reservation.StepMinutes
                          && durationMinutes <= Reservation.MaxDurationMinutes
                          && durationMinutes % Reservation.StepMinutes == 0;
        return timeOk && durationOk;
    }

    private static IQueryable<Reservation> OverlappingReservations(ApplicationDbContext db, DateTime start, int minutes)
    {
        DateTime end = start.AddMinutes(minutes);
        return db.Reservations.Where(r => r.Time < end && r.Time.AddMinutes(r.DurationMinutes) > start);
    }
}
