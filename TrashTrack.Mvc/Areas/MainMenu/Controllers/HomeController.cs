using Microsoft.AspNetCore.Mvc;

namespace TrashTrack.Mvc.Areas.MainMenu.Controllers;

[Area("MainMenu")]
public class HomeController : Controller
{
    [HttpGet]
    public IActionResult Index()
    {
        return View();
    }
}
