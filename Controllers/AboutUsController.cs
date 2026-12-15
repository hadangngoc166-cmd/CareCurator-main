using Microsoft.AspNetCore.Mvc;

namespace CareCurator.Controllers
{
    public class AboutUsController : Controller
    {
        public IActionResult Index()
        {
            return View("AboutUsView");
        }
    }
}
