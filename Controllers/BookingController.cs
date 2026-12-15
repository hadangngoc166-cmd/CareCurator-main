using CareCurator.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CareCurator.Controllers
{
    public class BookingController : Controller
    {
        private readonly CareCuratorContext _context;

        public BookingController(CareCuratorContext context)
        {
            _context = context;
        }

        // GET: /Booking
        public async Task<IActionResult> Index()
        {
            var services = await _context.Services
                .OrderBy(s => s.ServiceId)
                .ToListAsync();

            var employees = await _context.Users
                .Where(u => u.Role == "employee" && u.Status == "active")
                .OrderBy(u => u.FullName)
                .ToListAsync();

            ViewData["Services"] = services;
            ViewData["Employees"] = employees;

            return View("BookingView");
        }

        // POST: /Booking/Submit  —  nhận dữ liệu đặt lịch từ form
        [HttpPost]
        public async Task<IActionResult> Submit(
            long serviceId,
            string bookingDatetime,
            string address,
            string? notes,
            string? paymentMethod,
            long? employeeId)
        {
            // Kiểm tra đăng nhập
            var userIdStr = HttpContext.Session.GetString("UserId");
            if (string.IsNullOrEmpty(userIdStr))
            {
                return Json(new { success = false, message = "Vui lòng đăng nhập để đặt lịch." });
            }

            if (!DateTime.TryParse(bookingDatetime, out var parsedDatetime))
            {
                return Json(new { success = false, message = "Ngày giờ không hợp lệ." });
            }

            if (parsedDatetime < DateTime.Now.AddHours(1))
            {
                return Json(new { success = false, message = "Vui lòng đặt lịch ít nhất 1 giờ trước." });
            }

            var booking = new Booking
            {
                CustomerId      = long.Parse(userIdStr),
                ServiceId       = serviceId,
                BookingDatetime = parsedDatetime,
                Address         = address ?? "",
                Status          = "pending"
            };

            // Assign chosen employee if provided
            if (employeeId.HasValue && employeeId.Value > 0)
            {
                booking.EmployeeId = employeeId.Value;
            }

            _context.Bookings.Add(booking);
            await _context.SaveChangesAsync();

            // Tạo thông báo cho tất cả admin đang hoạt động
            var customerName = HttpContext.Session.GetString("UserName");
            var service = await _context.Services.FindAsync(serviceId);
            var serviceName = service != null ? service.ServiceName : $"Dịch vụ #{serviceId}";

            var admins = await _context.Users
                .Where(u => u.Role == "admin" && u.Status == "active")
                .ToListAsync();

            foreach (var admin in admins)
            {
                _context.Notifications.Add(new Notification
                {
                    UserId = admin.UserId,
                    Message = $"📋 [{booking.BookingDatetime:dd/MM/yyyy HH:mm}] Khách hàng {customerName} vừa đặt lịch dịch vụ: {serviceName} tại {address}",
                    IsRead = false
                });
            }

            if (admins.Any())
                await _context.SaveChangesAsync();

            return Json(new { success = true, bookingId = booking.BookingId, message = "Đặt lịch thành công!" });
        }

        // GET: /Booking/MyBookings  —  lịch sử đặt lịch của khách hàng
        public async Task<IActionResult> MyBookings()
        {
            var userIdStr = HttpContext.Session.GetString("UserId");
            if (string.IsNullOrEmpty(userIdStr))
                return RedirectToAction("Index", "Account");

            var userId = long.Parse(userIdStr);

            var bookings = await _context.Bookings
                .Include(b => b.Service)
                .Include(b => b.Employee)
                .Include(b => b.Complaints)
                .Include(b => b.Reviews)
                .Where(b => b.CustomerId == userId)
                .OrderByDescending(b => b.BookingDatetime)
                .ToListAsync();

            return View(bookings);
        }
    }
}
