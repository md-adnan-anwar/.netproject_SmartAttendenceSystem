using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using SmartAttendance.Models;

namespace SmartAttendance.Controllers;

public class HomeController : Controller
{
    public IActionResult Index()
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            if (User.IsInRole("Admin"))
            {
                return RedirectToAction("Index", "Admin");
            }

            if (User.IsInRole("Faculty"))
            {
                return RedirectToAction("Index", "Faculty");
            }

            if (User.IsInRole("Student"))
            {
                return RedirectToAction("Index", "Student");
            }
        }

        return View();
    }

    public IActionResult Privacy()
    {
        return View();
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
