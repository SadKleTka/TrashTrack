using Microsoft.AspNetCore.Mvc;

namespace TrashTrack.Mvc.Areas.AuthRegister.Controllers;

[Area("AuthRegister")]
public class HomeController : Controller
{
    [HttpGet]
    public IActionResult Index()
    {
        return View();
    }
}
