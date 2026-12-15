using CareCurator.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CareCurator.Controllers
{
    public class ServiceController : Controller
    {
        private readonly CareCuratorContext _context;

        public ServiceController(CareCuratorContext context)
        {
            _context = context;
        }

        // GET: /Service
        public async Task<IActionResult> Index()
        {
            var services = await _context.Services.OrderBy(s => s.ServiceId).ToListAsync();
            return View("ServiceView", services);
        }

        // Use conventional routing: /Service/Detail/1
        public async Task<IActionResult> Detail(int? id)
        {
            if (id == null) return RedirectToAction("Index");

            // Service.ServiceId is a long, ensure we pass a long to FindAsync
            var key = Convert.ToInt64(id.Value);
            var service = await _context.Services.FindAsync(key);
            if (service == null) return RedirectToAction("Index");

            ViewData["ServiceId"] = service.ServiceId;
            ViewData["ServiceName"] = service.ServiceName;
            ViewData["ServicePrice"] = service.Price;
            ViewData["ServiceImage"] = service.ImageUrl ?? string.Empty;
            ViewData["ServiceDescription"] = service.Description;

            // Return the single ServiceDetail view and pass the model so view can render dynamic data
            return View("ServiceDetail", service);
        }
    }
}