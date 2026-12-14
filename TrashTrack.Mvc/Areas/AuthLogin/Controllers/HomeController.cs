using Microsoft.AspNetCore.Mvc;

namespace TrashTrack.Mvc.Areas.AuthLogin.Controllers;

[Area("AuthLogin")]
public class HomeController : Controller
{
    [HttpGet]
    public IActionResult Index()
    {
        return View();
    }
}
