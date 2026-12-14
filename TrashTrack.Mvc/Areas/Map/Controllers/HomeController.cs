using Microsoft.AspNetCore.Mvc;

namespace TrashTrack.Mvc.Areas.Map.Controllers;

[Area("Map")]
public class HomeController : Controller
{
    [HttpGet]
    public IActionResult Index()
    {
        return View();
    }
}
