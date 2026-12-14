using Microsoft.AspNetCore.Mvc;

namespace TrashTrack.Mvc.Areas.Analysis.Controllers;

[Area("Analysis")]
public class HomeController : Controller
{
    [HttpGet]
    public IActionResult Index()
    {
        return View();
    }
}
