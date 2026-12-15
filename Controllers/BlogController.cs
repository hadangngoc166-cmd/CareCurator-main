using Microsoft.AspNetCore.Mvc;

namespace CareCurator.Controllers
{
    public class BlogController : Controller
    {
        public IActionResult Index()
        {
            return View("BlogView");
        }
    }
}
