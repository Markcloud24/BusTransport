using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using BusTransport.Data;
using BusTransport.Models;
using System;

namespace BusTransport.Controllers
{
    public class AccountController : Controller
    {
        private readonly AppDbContext _db;
        private readonly IPasswordHasher<User> _hasher;

        public AccountController(AppDbContext db, IPasswordHasher<User> hasher)
        {
            _db = db;
            _hasher = hasher;
        }

        [HttpGet]
        public IActionResult Register() => View();

        [HttpPost]
        public IActionResult Register(User model, string password)
        {
            if (!ModelState.IsValid) return View(model);

            if (_db.Users.Any(u => u.Email == model.Email))
            {
                ModelState.AddModelError("Email", "Email already in use");
                return View(model);
            }

            model.PasswordHash = _hasher.HashPassword(model, password);
            model.Role = "Passenger";
            _db.Users.Add(model);
            _db.SaveChanges();

            TempData["Success"] = "Registration successful. Please log in.";
            return RedirectToAction("Login");
        }

        [HttpGet]
        public IActionResult Login() => View();

        [HttpPost]
        public IActionResult Login(string email, string password)
        {

            var user = _db.Users.FirstOrDefault(u => u.Email == email);

            if (user == null)
            {
                ViewBag.Error = "Invalid credentials";
                return View();
            }

           
            var res = _hasher.VerifyHashedPassword(user, user.PasswordHash, password);
            if (res == PasswordVerificationResult.Failed)
            {
                ViewBag.Error = "Invalid credentials";
                return View();
            }

            HttpContext.Session.SetInt32("UserId", user.Id);
            HttpContext.Session.SetString("UserName", user.Name);
            HttpContext.Session.SetString("UserRole", user.Role);

            if (user.Role == "Passenger")
            {
                return RedirectToAction("Dashboard", "Passenger");  // ← Add this
            }
            if (user.Role == "Admin") return RedirectToAction("Dashboard", "Admin");
            return RedirectToAction("Index", "Trips");

        }

        public IActionResult Logout()
        {
            HttpContext.Session.Clear();
            return RedirectToAction("Login");
        }
    }
}
