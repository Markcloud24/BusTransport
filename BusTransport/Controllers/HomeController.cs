using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using BusTransport.Data;
using System.Diagnostics;
using BusTransport.Models;
using System.Linq;


namespace BusTransport.Controllers
{
    public class HomeController : Controller
    {
        private readonly ILogger<HomeController> _logger;
        private readonly AppDbContext _db;

        // Inject both logger and database context
        public HomeController(ILogger<HomeController> logger, AppDbContext db)
        {
            _logger = logger;
            _db = db;
        }

        
        public IActionResult Index()
        {

            return View();
        }

        // 🔒 Redirect users who try to access Login/Register here (handled by AccountController)
        public IActionResult Login()
        {
            return RedirectToAction("Login", "Account");
        }

        public IActionResult Register()
        {
            return RedirectToAction("Register", "Account");
        }

        // ⚠️ Error handler
        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }
    }
}
