using Microsoft.AspNetCore.Mvc;

namespace TrashTrack.Mvc.Areas.CityCamera.Controllers;

[Area("CityCamera")]
public class HomeController : Controller
{
    [HttpGet]
    public IActionResult Index()
    {
        return View();
    }
}
