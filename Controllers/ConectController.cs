using Microsoft.AspNetCore.Mvc;

namespace CareCurator.Controllers
{
    public class ConectController : Controller
    {
        public IActionResult Index()
        {
            return View("ShareView");
        }
        public IActionResult Conect()
        {
            return View("MailView");
        }
    }
}
