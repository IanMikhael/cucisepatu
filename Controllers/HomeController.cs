using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using MyKicksBuddy.Models;
using Dapper;
using MyKicksBuddy.Data;

namespace MyKicksBuddy.Controllers;

public class HomeController : Controller
{
    private readonly ILogger<HomeController> _logger;

    public HomeController(ILogger<HomeController> logger)
    {
        _logger = logger;
    }

    public IActionResult Index()
    {
        return View();
    }

    [HttpGet]
    public async Task<IActionResult> Services([FromServices] IDbConnectionFactory factory)
    {
        using var connection = factory.CreateConnection();
        var services = await connection.QueryAsync("SELECT name, description, price, estimated_duration_days AS days FROM services WHERE is_active = 1 ORDER BY id");
        return Json(services);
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
