using Microsoft.AspNetCore.Mvc;

public class PassengerController : Controller
{
    public IActionResult Dashboard()
    {
        var userId = HttpContext.Session.GetInt32("UserId");
        if (userId == null) return RedirectToAction("Login", "Account");
        return View();
    }
}