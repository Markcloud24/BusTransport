namespace BusTransport.Models
{
    public class Seat
    {
        public int Id { get; set; }
        public int TripId { get; set; }
        public Trip? Trip { get; set; }

        public int SeatNumber { get; set; }      // 1..N
        public bool IsBooked { get; set; } = false;
        public int? BookingId { get; set; }      // link when booked
    }
}
