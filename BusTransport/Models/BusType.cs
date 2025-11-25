namespace BusTransport.Models
{
    public class BusType
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty; // e.g., "Standard 40-seater"
        public int TotalSeats { get; set; } = 40;

        // Optional JSON layout (not required, but useful later)
        public string? SeatLayoutJson { get; set; }
    }
}
