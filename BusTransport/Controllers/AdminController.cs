 using Microsoft.AspNetCore.Mvc;
using BusTransport.Data;
using BusTransport.Models;
using System;
using Microsoft.EntityFrameworkCore;
using System.Linq;

namespace BusTransport.Controllers
{
    public class AdminController : Controller
    {
        private readonly AppDbContext _db;
        public AdminController(AppDbContext db) { _db = db; }

        public IActionResult Dashboard()
        {
            ViewBag.TotalTrips = _db.Trips.Count();
            ViewBag.TotalBookings = _db.Bookings.Count();
            ViewBag.TotalRevenue = _db.Bookings.Sum(b => b.TotalFare);
            ViewBag.RecentTrips = _db.Trips.OrderByDescending(t => t.Schedule).Take(5).ToList();
            return View();
        }

        [HttpGet]
        public IActionResult ManageTrips()
        {
            var trips = _db.Trips.ToList();
            return View(trips);
        }

        // ----------------- CREATE TRIP -----------------
        [HttpGet]
        public IActionResult CreateTrip()
        {
            return View();
        }

        [HttpPost]
        public IActionResult CreateTrip(Trip model)
        {
            if (!ModelState.IsValid)
                return View(model);

            _db.Trips.Add(model);
            // Force date to today so time-only can be stored safely
            model.Schedule = DateTime.Today.Add(model.Schedule.TimeOfDay);

            _db.SaveChanges();

            TempData["Success"] = "Trip created successfully!";
            return RedirectToAction("ManageTrips");
        }

        // ----------------- EDIT TRIP -----------------
        [HttpGet]
        public IActionResult EditTrip(int id)
        {
            var trip = _db.Trips.Find(id);
            if (trip == null)
                return NotFound();

            return View(trip);
        }

        [HttpPost]
        public IActionResult EditTrip(Trip model)
        {
            if (!ModelState.IsValid)
                return View(model);

            _db.Trips.Update(model);
            // Force date to today so time-only can be stored safely
            model.Schedule = DateTime.Today.Add(model.Schedule.TimeOfDay);

            _db.SaveChanges();

            TempData["Success"] = "Trip updated successfully!";
            return RedirectToAction("ManageTrips");
        }

        // ----------------- DELETE TRIP -----------------
        [HttpGet]
        public IActionResult DeleteTrip(int id)
        {
            var trip = _db.Trips.Find(id);
            if (trip == null)
                return NotFound();

            _db.Trips.Remove(trip);
            _db.SaveChanges();

            TempData["Success"] = "Trip deleted successfully!";
            return RedirectToAction("ManageTrips");
        }

        // ----------------- DETAILS -----------------
        [HttpGet]
        public IActionResult TripDetails(int id)
        {
            var trip = _db.Trips.Find(id);
            if (trip == null)
                return NotFound();

            return View(trip);
        }

        // ----------------- VIEW ALL BOOKINGS (ADMIN) -----------------
        public IActionResult ViewBookings()
        {
            var bookings = _db.Bookings
                .Include(b => b.Trip)
                .Include(b => b.Passenger)
                .OrderByDescending(b => b.BookingDate)
                .ToList();

            return View(bookings);
        }

        // ----------------- RESET SEATS FOR A TRIP -----------------
        [HttpPost]
        public IActionResult ResetSeats(int tripId, bool deleteBookings = false)
        {
            var seats = _db.Seats.Where(s => s.TripId == tripId).ToList();
            foreach (var s in seats)
            {
                s.IsBooked = false;
                s.BookingId = null;
            }

            if (deleteBookings)
            {
                // delete associated booking seats & bookings for that trip (use with caution)
                var bookings = _db.Bookings.Where(b => b.TripId == tripId).ToList();
                foreach (var b in bookings)
                {
                    var bs = _db.BookingSeats.Where(x => x.BookingId == b.Id);
                    _db.BookingSeats.RemoveRange(bs);
                }
                _db.Bookings.RemoveRange(bookings);
            }

            // Optionally reset Trip.AvailableSeats to total seats count
            var trip = _db.Trips.FirstOrDefault(t => t.Id == tripId);
            if (trip != null)
            {
                // find total seats from seats table, fallback to current AvailableSeats
                var totalSeats = _db.Seats.Count(s => s.TripId == tripId);
                if (totalSeats > 0) trip.AvailableSeats = totalSeats;
            }

            _db.SaveChanges();
            TempData["Success"] = "Seats reset for trip " + tripId;
            return RedirectToAction("ManageTrips");
        }
        
        // ----------------- APPROVE BOOKING -----------------
        [HttpPost]
        public IActionResult ApproveBooking(int bookingId)
        {
            // ✅ IMPORTANT: Include Passenger data for receipt generation
            var booking = _db.Bookings
                .Include(b => b.Trip)
                .Include(b => b.Passenger)  // ← ADD THIS LINE
                .Include(b => b.BookingSeats).ThenInclude(bs => bs.Seat)
                .FirstOrDefault(b => b.Id == bookingId);

            if (booking == null)
            {
                TempData["Error"] = "Booking not found.";
                return RedirectToAction("ViewBookings");
            }

            if (booking.BookingStatus == "Approved")
            {
                TempData["Error"] = "Booking is already approved.";
                return RedirectToAction("ViewBookings");
            }

            // Set status to Approved
            booking.BookingStatus = "Approved";
            booking.IsNotificationSeen = false;

            // Decrement available seats
            if (booking.Trip != null)
            {
                booking.Trip.AvailableSeats -= booking.SeatCount;
                if (booking.Trip.AvailableSeats < 0) booking.Trip.AvailableSeats = 0;
            }

            // ✅ Generate receipt with passenger name
            var receiptPath = GenerateReceiptFile(booking);
            booking.ReceiptFilePath = receiptPath;

            _db.SaveChanges();

            TempData["Success"] = $"Booking {booking.ReferenceNumber} has been approved! Passenger will be notified.";
            return RedirectToAction("ViewBookings");
        }
        // ----------------- DISAPPROVE BOOKING -----------------
        [HttpPost]
        public IActionResult DisapproveBooking(int bookingId)
        {
            var booking = _db.Bookings
                .Include(b => b.Trip)
                .Include(b => b.BookingSeats).ThenInclude(bs => bs.Seat)
                .FirstOrDefault(b => b.Id == bookingId);

            if (booking == null)
            {
                TempData["Error"] = "Booking not found.";
                return RedirectToAction("ViewBookings");
            }

            // ✅ Set status to Disapproved
            booking.BookingStatus = "Disapproved";
            booking.IsNotificationSeen = false; // Reset so passenger gets notified

            // ✅ Free up the seats
            var seats = _db.BookingSeats.Where(bs => bs.BookingId == booking.Id).Include(bs => bs.Seat).ToList();
            foreach (var bs in seats)
            {
                if (bs.Seat != null)
                {
                    bs.Seat.IsBooked = false;
                    bs.Seat.BookingId = null;
                }
            }

            _db.SaveChanges();

            TempData["Success"] = $"Booking {booking.ReferenceNumber} has been disapproved. Passenger will be notified.";
            return RedirectToAction("ViewBookings");
        }

        // In AdminController
        public IActionResult FinancialReports()
        {
            var totalRevenue = _db.Bookings.Sum(b => b.TotalFare);
            var totalBookings = _db.Bookings.Count();
            // ... more calculations

            return View();
        }

        private string GenerateReceiptFile(Booking booking)
        {
            var receiptsDir = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "uploads", "receipts");
            if (!Directory.Exists(receiptsDir)) Directory.CreateDirectory(receiptsDir);

            var fileName = $"{booking.ReferenceNumber}.html";
            var filePath = Path.Combine(receiptsDir, fileName);

            // Get seat numbers
            var seatNumbers = _db.BookingSeats
                .Where(bs => bs.BookingId == booking.Id)
                .Include(bs => bs.Seat)
                .Select(bs => bs.Seat!.SeatNumber)
                .OrderBy(n => n)
                .ToList();

            // Get passenger name (Important: Load passenger info)
            var passengerName = booking.Passenger?.Name ?? "N/A";
            var passengerEmail = booking.Passenger?.Email ?? "N/A";

            var html = $@"
<!DOCTYPE html>
<html lang='en'>
<head>
    <meta charset='utf-8'>
    <meta name='viewport' content='width=device-width, initial-scale=1.0'>
    <title>Booking Receipt - {booking.ReferenceNumber}</title>
    <link href='https://fonts.googleapis.com/css2?family=Poppins:wght@300;400;600;700&display=swap' rel='stylesheet'>
    <style>
        * {{
            margin: 0;
            padding: 0;
            box-sizing: border-box;
        }}
        
        body {{
            font-family: 'Poppins', Arial, sans-serif;
            background: linear-gradient(135deg, #667eea 0%, #764ba2 100%);
            padding: 40px 20px;
            color: #333;
        }}
        
        .receipt-container {{
            max-width: 700px;
            margin: 0 auto;
            background: white;
            border-radius: 20px;
            overflow: hidden;
            box-shadow: 0 20px 60px rgba(0, 0, 0, 0.3);
        }}
        
        .receipt-header {{
            background: linear-gradient(135deg, #28a745, #20c997);
            color: white;
            padding: 40px 30px;
            text-align: center;
            position: relative;
        }}
        
        .check-icon {{
            width: 80px;
            height: 80px;
            background: rgba(255, 255, 255, 0.2);
            border-radius: 50%;
            display: inline-flex;
            align-items: center;
            justify-content: center;
            font-size: 3rem;
            margin-bottom: 15px;
        }}
        
        .receipt-header h1 {{
            font-size: 2rem;
            font-weight: 700;
            margin-bottom: 5px;
        }}
        
        .receipt-header p {{
            font-size: 1.1rem;
            opacity: 0.95;
        }}
        
        .approved-badge {{
            position: absolute;
            top: 20px;
            right: 20px;
            background: rgba(255, 255, 255, 0.3);
            padding: 8px 20px;
            border-radius: 50px;
            font-weight: 700;
            font-size: 0.9rem;
            backdrop-filter: blur(10px);
        }}
        
        .receipt-body {{
            padding: 40px 30px;
        }}
        
        .info-section {{
            margin-bottom: 30px;
        }}
        
        .section-title {{
            font-size: 0.85rem;
            text-transform: uppercase;
            color: #666;
            letter-spacing: 1px;
            margin-bottom: 15px;
            padding-bottom: 10px;
            border-bottom: 2px solid #f0f0f0;
        }}
        
        .info-row {{
            display: flex;
            justify-content: space-between;
            padding: 12px 0;
            border-bottom: 1px solid #f8f9fa;
        }}
        
        .info-row:last-child {{
            border-bottom: none;
        }}
        
        .info-label {{
            color: #666;
            font-weight: 500;
        }}
        
        .info-value {{
            color: #333;
            font-weight: 600;
            text-align: right;
        }}
        
        .passenger-info {{
            background: linear-gradient(135deg, #f8f9fa, #e9ecef);
            padding: 20px;
            border-radius: 12px;
            margin-bottom: 25px;
        }}
        
        .passenger-name {{
            font-size: 1.3rem;
            font-weight: 700;
            color: #333;
            margin-bottom: 5px;
        }}
        
        .passenger-email {{
            color: #666;
            font-size: 0.95rem;
        }}
        
        .route-display {{
            display: flex;
            align-items: center;
            justify-content: space-between;
            padding: 20px;
            background: linear-gradient(135deg, #667eea, #764ba2);
            border-radius: 12px;
            color: white;
            margin-bottom: 25px;
        }}
        
        .route-point {{
            text-align: center;
        }}
        
        .route-label {{
            font-size: 0.75rem;
            opacity: 0.9;
            text-transform: uppercase;
            letter-spacing: 1px;
        }}
        
        .route-name {{
            font-size: 1.3rem;
            font-weight: 700;
            margin-top: 5px;
        }}
        
        .route-arrow {{
            font-size: 1.5rem;
            opacity: 0.8;
        }}
        
        .seats-display {{
            display: flex;
            flex-wrap: wrap;
            gap: 10px;
            margin-top: 10px;
        }}
        
        .seat-badge {{
            background: linear-gradient(135deg, #667eea, #764ba2);
            color: white;
            padding: 8px 16px;
            border-radius: 8px;
            font-weight: 600;
            font-size: 0.9rem;
        }}
        
        .total-section {{
            background: linear-gradient(135deg, #f8f9fa, #e9ecef);
            padding: 25px;
            border-radius: 12px;
            margin-top: 30px;
        }}
        
        .total-label {{
            font-size: 1.1rem;
            color: #666;
            margin-bottom: 10px;
        }}
        
        .total-amount {{
            font-size: 2.5rem;
            font-weight: 700;
            color: #28a745;
        }}
        
        .receipt-footer {{
            background: #f8f9fa;
            padding: 30px;
            text-align: center;
            border-top: 2px solid #e9ecef;
        }}
        
        .footer-text {{
            color: #666;
            font-size: 0.9rem;
            line-height: 1.6;
        }}
        
        .generated-date {{
            margin-top: 20px;
            padding-top: 20px;
            border-top: 1px solid #dee2e6;
            color: #999;
            font-size: 0.85rem;
            font-style: italic;
        }}
        
        .qr-section {{
            text-align: center;
            margin-top: 20px;
            padding: 20px;
            background: white;
            border-radius: 12px;
        }}
        
        @media print {{
            body {{
                background: white;
                padding: 0;
            }}
            
            .receipt-container {{
                box-shadow: none;
            }}
        }}
    </style>
</head>
<body>
    <div class='receipt-container'>
        <!-- Header -->
        <div class='receipt-header'>
            <div class='approved-badge'>✓ APPROVED</div>
            <div class='check-icon'>✓</div>
            <h1>Booking Receipt</h1>
            <p>Your booking has been confirmed</p>
        </div>
        
        <!-- Body -->
        <div class='receipt-body'>
            <!-- Passenger Information -->
            <div class='passenger-info'>
                <div class='section-title'>Passenger Information</div>
                <div class='passenger-name'>👤 {passengerName}</div>
                <div class='passenger-email'>✉️ {passengerEmail}</div>
            </div>
            
            <!-- Booking Reference -->
            <div class='info-section'>
                <div class='section-title'>Booking Details</div>
                <div class='info-row'>
                    <span class='info-label'>Reference Number</span>
                    <span class='info-value'>{booking.ReferenceNumber}</span>
                </div>
                <div class='info-row'>
                    <span class='info-label'>Booking Date</span>
                    <span class='info-value'>{booking.BookingDate:MMM dd, yyyy - hh:mm tt}</span>
                </div>
                <div class='info-row'>
                    <span class='info-label'>Booking Status</span>
                    <span class='info-value' style='color: #28a745;'>APPROVED ✓</span>
                </div>
            </div>
            
            <!-- Trip Route -->
            <div class='route-display'>
                <div class='route-point'>
                    <div class='route-label'>From</div>
                    <div class='route-name'>{booking.Trip!.Origin}</div>
                </div>
                <div class='route-arrow'>→</div>
                <div class='route-point'>
                    <div class='route-label'>To</div>
                    <div class='route-name'>{booking.Trip.Destination}</div>
                </div>
            </div>
            
            <!-- Trip Details -->
            <div class='info-section'>
                <div class='section-title'>Trip Information</div>
                <div class='info-row'>
                    <span class='info-label'>Schedule</span>
                    <span class='info-value'>{booking.Trip.Schedule:MMM dd, yyyy - hh:mm tt}</span>
                </div>
                <div class='info-row'>
                    <span class='info-label'>Number of Seats</span>
                    <span class='info-value'>{booking.SeatCount} seat(s)</span>
                </div>
                <div class='info-row'>
                    <span class='info-label'>Seat Numbers</span>
                    <div class='seats-display'>
                        {string.Join("", seatNumbers.Select(n => $"<span class='seat-badge'>Seat {n}</span>"))}
                    </div>
                </div>
            </div>
            
            <!-- Payment Details -->
            <div class='info-section'>
                <div class='section-title'>Payment Information</div>
                <div class='info-row'>
                    <span class='info-label'>Payment Method</span>
                    <span class='info-value'>{booking.PaymentMethod}</span>
                </div>
                <div class='info-row'>
                    <span class='info-label'>Payment Status</span>
                    <span class='info-value' style='color: #28a745;'>PAID ✓</span>
                </div>
            </div>
            
            <!-- Total Amount -->
            <div class='total-section'>
                <div class='total-label'>Total Amount Paid</div>
                <div class='total-amount'>₱{booking.TotalFare:N2}</div>
            </div>
        </div>
        
        <!-- Footer -->
        <div class='receipt-footer'>
            <div class='footer-text'>
                <strong>Thank you for choosing BusLink!</strong><br>
                Please arrive at the departure point at least 15 minutes before scheduled departure.<br>
                Present this receipt or your reference number for boarding.<br>
                For any inquiries, please contact our support team.
            </div>
            <div class='generated-date'>
                Generated: {DateTime.Now:MMM dd, yyyy - hh:mm tt}
            </div>
        </div>
    </div>
</body>
</html>";

            System.IO.File.WriteAllText(filePath, html);
            return $"/uploads/receipts/{fileName}";
        }

        // ----------------- BUS TYPES (simple list + create) -----------------
        public IActionResult BusTypes()
        {
            var list = _db.BusTypes.ToList();
            return View(list);
        }

        [HttpGet]
        public IActionResult CreateBusType()
        {
            return View();
        }

        [HttpPost]
        public IActionResult CreateBusType(BusType model)
        {
            if (!ModelState.IsValid) return View(model);
            _db.BusTypes.Add(model);
            _db.SaveChanges();
            TempData["Success"] = "Bus type created.";
            return RedirectToAction("BusTypes");
        }
    }
}
