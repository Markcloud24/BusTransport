using Microsoft.AspNetCore.Mvc;
using BusTransport.Data;
using System;

namespace BusTransport.Controllers
{
    public class TripsController : Controller
    {
        private readonly AppDbContext _db;
        public TripsController(AppDbContext db) { _db = db; }

        public IActionResult Index()
        {
            var trips = _db.Trips.OrderBy(t => t.Schedule).ToList();
            return View(trips);
        }

        public IActionResult Details(int id)
        {
            var trip = _db.Trips.Find(id);
            if (trip == null) return NotFound();
            return View(trip);
        }
    }
}
