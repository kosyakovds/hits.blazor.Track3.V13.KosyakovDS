namespace Track3.Data.Models;

public class Reservation
{
    public const int StepMinutes = 15;
    public const int MaxDurationMinutes = 180;

    public int Id { get; set; }
    public int TableNumber { get; set; }
    public RestaurantTable Table { get; set; } = null!;
    public Customer Customer { get; set; } = new Customer();
    public string UserId { get; set; } = "";
    public DateTime Time { get; set; }
    public int DurationMinutes { get; set; } = 60;
}