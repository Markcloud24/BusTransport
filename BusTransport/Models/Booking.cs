namespace BusTransport.Models;
using System.ComponentModel.DataAnnotations.Schema;

public class Booking
{
    public int Id { get; set; }
    public int PassengerId { get; set; }
    [ForeignKey("PassengerId")] public User? Passenger { get; set; }
    public int TripId { get; set; }
    [ForeignKey("TripId")] public Trip? Trip { get; set; }
    public int SeatCount { get; set; }
    public decimal TotalFare { get; set; }
    public DateTime BookingDate { get; set; } = DateTime.Now;

    public string PaymentMethod { get; set; } = "Pending";
    public string PaymentStatus { get; set; } = "Pending";
    public string ReferenceNumber { get; set; } = string.Empty;
    public string? ReceiptFilePath { get; set; }
    public string? GcashQrPath { get; set; }

    // ✅ ADD THESE TWO NEW PROPERTIES
    public string BookingStatus { get; set; } = "Pending"; // "Pending", "Approved", "Disapproved"
    public bool IsNotificationSeen { get; set; } = false;  // Track if passenger saw the notification

    public ICollection<BookingSeat>? BookingSeats { get; set; }
}