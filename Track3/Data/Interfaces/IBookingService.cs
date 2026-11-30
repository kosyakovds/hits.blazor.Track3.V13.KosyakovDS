using Track3.Data.Models;

namespace Track3.Data.Interfaces;

public interface IBookingService
{
    event Action? ReservationsChanged;

    Task<List<RestaurantTable>> GetTablesAsync();
    Task<List<int>> GetReservedTableNumbersAsync(DateTime time);
    Task<List<Reservation>> GetReservationsAsync(string userId);
    Task<Reservation?> GetReservationAsync(int id, string userId);
    Task<BookingSaveResult> SaveAsync(int? id, int tableNumber, string name, DateTime time, int durationMinutes, string userId);
    Task<bool> CancelAsync(int id, string userId);
}
