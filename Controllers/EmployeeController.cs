using CareCurator.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CareCurator.Controllers
{
    public class EmployeeController : Controller
    {
        private readonly CareCuratorContext _context;

        public EmployeeController(CareCuratorContext context)
        {
            _context = context;
        }

        private bool IsEmployee()
        {
            var role = HttpContext.Session.GetString("UserRole");
            return role == "employee" || role == "admin";
        }

        private long CurrentUserId()
        {
            var id = HttpContext.Session.GetString("UserId");
            return long.TryParse(id, out var result) ? result : 0;
        }

        // GET: /Employee/Dashboard
        public async Task<IActionResult> Dashboard()
        {
            if (!IsEmployee())
                return RedirectToAction("Index", "Account");

            var userId = CurrentUserId();

            ViewData["UserName"] = HttpContext.Session.GetString("UserName");
            ViewData["MyBookings"] = await _context.Bookings
                .CountAsync(b => b.EmployeeId == userId);
            ViewData["PendingBookings"] = await _context.Bookings
                .CountAsync(b => b.EmployeeId == userId && b.Status == "pending");

            var mySchedule = await _context.Bookings
                .Include(b => b.Customer)
                .Include(b => b.Service)
                .Where(b => b.EmployeeId == userId && b.BookingDatetime >= DateTime.Today)
                .OrderBy(b => b.BookingDatetime)
                .Take(10)
                .ToListAsync();

            return View(mySchedule);
        }

        // POST: /Employee/UpdateStatus  —  nhân viên cập nhật trạng thái lịch hẹn
        [HttpPost]
        public async Task<IActionResult> UpdateStatus(long bookingId, string status)
        {
            if (!IsEmployee())
                return Json(new { success = false });

            var userId  = CurrentUserId();
            var booking = await _context.Bookings.FindAsync(bookingId);

            if (booking == null || booking.EmployeeId != userId)
                return Json(new { success = false, message = "Không có quyền cập nhật lịch hẹn này." });

            booking.Status = status;
            await _context.SaveChangesAsync();

            return Json(new { success = true });
        }
    }
}
