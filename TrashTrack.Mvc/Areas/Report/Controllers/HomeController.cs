using Microsoft.AspNetCore.Mvc;

namespace TrashTrack.Mvc.Areas.Report.Controllers;

[Area("Report")]
public class HomeController : Controller
{
    [HttpGet]
    public IActionResult Index()
    {
        return View();
    }
}
