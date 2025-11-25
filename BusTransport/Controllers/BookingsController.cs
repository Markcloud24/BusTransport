using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using BusTransport.Data;
using BusTransport.Models;
using System;
using System.Linq;
using Microsoft.AspNetCore.Http;
using System.IO;
using System.Collections.Generic;
using System.Net.WebSockets;

namespace BusTransport.Controllers
{
    public class BookingsController : Controller
    {
        private readonly AppDbContext _db;
        public BookingsController(AppDbContext db) { _db = db; }

        // ------------ existing Book method kept for backward compatibility ------------
        [HttpPost]
        public IActionResult StartBooking(int tripId)
        {
            var userId = HttpContext.Session.GetInt32("UserId");
            if (userId == null)
                return RedirectToAction("Login", "Account");

            var trip = _db.Trips.Find(tripId);
            if (trip == null)
            {
                TempData["Error"] = "Trip not found.";
                return RedirectToAction("Index", "Trips");
            }

            return RedirectToAction("SelectSeat", new { tripId });
        }


        // ------------ MyBookings ------------
        public IActionResult MyBookings()
        {
            var userId = HttpContext.Session.GetInt32("UserId");
            if (userId == null) return RedirectToAction("Login", "Account");

            var bookings = _db.Bookings
                .Include(b => b.Trip)
                .Include(b => b.BookingSeats).ThenInclude(bs => bs.Seat)
                .Where(b => b.PassengerId == userId.Value)
                .OrderByDescending(b => b.BookingDate)
                .ToList();

            return View(bookings);
        }

        // ------------ SelectSeat (renders seat map) ------------
        public IActionResult SelectSeat(int tripId)
        {
            var trip = _db.Trips.FirstOrDefault(t => t.Id == tripId);
            if (trip == null) return RedirectToAction("Index", "Trips");

            // Ensure seats for this trip exist (initial seeding)
            var seatsExist = _db.Seats.Any(s => s.TripId == tripId);
            if (!seatsExist)
            {
                // create seat records based on trip.AvailableSeats (or default 40)
                int totalSeats = trip.AvailableSeats > 0 ? trip.AvailableSeats : 40;
                for (int i = 1; i <= totalSeats; i++)
                {
                    _db.Seats.Add(new Seat { TripId = tripId, SeatNumber = i });
                }
                _db.SaveChanges();
            }

            var seats = _db.Seats.Where(s => s.TripId == tripId).OrderBy(s => s.SeatNumber).ToList();
            ViewBag.Trip = trip;
            return View(seats); // view model: List<Seat>
        }

        // ------------ ProceedToPayment (reserves seats in a transaction) ------------
        [HttpPost]
        public IActionResult ProceedToPayment(int tripId, List<int> selectedSeatIds)
        {
            var userId = HttpContext.Session.GetInt32("UserId");
            if (userId == null) return RedirectToAction("Login", "Account");

            if (selectedSeatIds == null || selectedSeatIds.Count == 0)
            {
                TempData["Error"] = "Please select at least one seat.";
                return RedirectToAction("SelectSeat", new { tripId });
            }

            var trip = _db.Trips.Find(tripId);
            if (trip == null) return RedirectToAction("Index", "Trips");

            var seats = _db.Seats
                .Where(s => selectedSeatIds.Contains(s.Id))
                .ToList();

            if (seats.Any(s => s.IsBooked))
            {
                TempData["Error"] = "One or more selected seats are already booked.";
                return RedirectToAction("SelectSeat", new { tripId });
            }

            var booking = new Booking
            {
                PassengerId = userId.Value,
                TripId = tripId,
                SeatCount = seats.Count,
                TotalFare = trip.Fare * seats.Count,
                ReferenceNumber = GenerateReferenceNumber(),
                PaymentMethod = "Pending",
                PaymentStatus = "Pending"
            };

            _db.Bookings.Add(booking);
            _db.SaveChanges();

            foreach (var seat in seats)
            {
                seat.IsBooked = true;
                seat.BookingId = booking.Id;

                _db.BookingSeats.Add(new BookingSeat
                {
                    BookingId = booking.Id,
                    SeatId = seat.Id
                });
            }

            _db.SaveChanges();

            return RedirectToAction("Payment", new { bookingId = booking.Id });
        }


        // ------------ Payment (show payment page with upload) ------------
        public IActionResult Payment(int bookingId)
        {
            var booking = _db.Bookings
                .Include(b => b.Trip)
                .Include(b => b.BookingSeats).ThenInclude(bs => bs.Seat)
                .FirstOrDefault(b => b.Id == bookingId);

            if (booking == null) return RedirectToAction("Index", "Trips");
            return View(booking);
        }

        // ------------ ConfirmPayment (handles method + file upload) ------------
        [HttpPost]
        public IActionResult ConfirmPayment(int bookingId, string method, IFormFile? gcashQr)
        {
            var booking = _db.Bookings
                .Include(b => b.Trip)
                .Include(b => b.BookingSeats).ThenInclude(bs => bs.Seat)
                .FirstOrDefault(b => b.Id == bookingId);

            if (booking == null) return RedirectToAction("Index", "Trips");

            // Save QR image if provided (for GCash)
            if (!string.IsNullOrWhiteSpace(method) && method.ToLower() == "gcash" && gcashQr != null && gcashQr.Length > 0)
            {
                var uploads = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "uploads", "gcash");
                if (!Directory.Exists(uploads)) Directory.CreateDirectory(uploads);

                var fileName = $"{booking.ReferenceNumber}_{Path.GetFileName(gcashQr.FileName)}";
                var filePath = Path.Combine(uploads, fileName);
                using (var fs = new FileStream(filePath, FileMode.Create))
                {
                    gcashQr.CopyTo(fs);
                }
                booking.GcashQrPath = $"/uploads/gcash/{fileName}";
            }

            booking.PaymentMethod = method ?? "Cash";
            booking.PaymentStatus = "Paid";

            // ✅ CHANGED: Set BookingStatus to Pending (waiting for admin approval)
            booking.BookingStatus = "Pending";

            // ❌ DON'T decrement available seats yet (only when approved)
            // ❌ DON'T generate receipt yet (only when approved)

            _db.SaveChanges();

            TempData["Success"] = $"Payment submitted! Booking {booking.ReferenceNumber} is awaiting admin approval.";
            return RedirectToAction("MyBookings");
        }
        // ------------ Mark Notification as Seen ------------
        [HttpPost]
        public IActionResult MarkNotificationSeen(int bookingId)
        {
            var userId = HttpContext.Session.GetInt32("UserId");
            if (userId == null) return RedirectToAction("Login", "Account");

            var booking = _db.Bookings.FirstOrDefault(b => b.Id == bookingId && b.PassengerId == userId.Value);
            if (booking != null)
            {
                booking.IsNotificationSeen = true;
                _db.SaveChanges();
            }

            return RedirectToAction("MyBookings");
        }

        // ------------ Helpers ------------
        private string GenerateReferenceNumber()
        {
            var rnd = Guid.NewGuid().ToString("N").Substring(0, 4).ToUpper();
            return $"BK-{DateTime.UtcNow:yyyyMMdd}-{rnd}";
        }

        // In AdminController.cs - Replace the GenerateReceiptFile method

      
        // ------------ Cancel booking (user) ------------
        [HttpPost]
        public IActionResult Cancel(int id)
        {
            var userId = HttpContext.Session.GetInt32("UserId");
            if (userId == null) return RedirectToAction("Login", "Account");

            var booking = _db.Bookings
                .Include(b => b.Trip)
                .Include(b => b.BookingSeats)
                .FirstOrDefault(b => b.Id == id && b.PassengerId == userId.Value);

            if (booking == null)
            {
                TempData["Error"] = "Booking not found.";
                return RedirectToAction("MyBookings");
            }

            // Restore seats and free seat records
            var seats = _db.BookingSeats.Where(bs => bs.BookingId == booking.Id).Include(bs => bs.Seat).ToList();
            foreach (var bs in seats)
            {
                if (bs.Seat != null)
                {
                    bs.Seat.IsBooked = false;
                    bs.Seat.BookingId = null;
                }
            }

            // Restore counters
            if (booking.Trip != null)
            {
                booking.Trip.AvailableSeats += booking.SeatCount;
            }

            // remove booking seats then booking
            _db.BookingSeats.RemoveRange(seats);
            _db.Bookings.Remove(booking);
            _db.SaveChanges();

            TempData["Success"] = "Booking successfully canceled.";
            return RedirectToAction("MyBookings");
        }
    }
}
