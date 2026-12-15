using CareCurator.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CareCurator.Controllers
{
    public class CustomerController : Controller
    {
        private readonly CareCuratorContext _context;

        public CustomerController(CareCuratorContext context)
        {
            _context = context;
        }

        private bool IsCustomer() => HttpContext.Session.GetString("UserRole") == "customer";

        private IActionResult UnauthorizedToCustomer() => RedirectToAction("Index", "Account");

        [HttpGet]
        public IActionResult Index()
        {
            if (!IsCustomer()) return UnauthorizedToCustomer();
            return View("Index");
        }

        public async Task<IActionResult> Reviews()
        {
            if (!IsCustomer()) return UnauthorizedToCustomer();

            var uid = HttpContext.Session.GetString("UserId");
            if (string.IsNullOrEmpty(uid)) return RedirectToAction("Index", "Account");
            if (!long.TryParse(uid, out var userId)) return RedirectToAction("Index", "Account");

            var reviews = await _context.Reviews
                .Include(r => r.Booking).ThenInclude(b => b.Service)
                .Include(r => r.Booking).ThenInclude(b => b.Employee)
                .Where(r => r.Booking.CustomerId == userId)
                .OrderByDescending(r => r.ReviewId)
                .ToListAsync();

            return View(reviews);
        }

        public async Task<IActionResult> Complaints()
        {
            if (!IsCustomer()) return UnauthorizedToCustomer();

            var uid = HttpContext.Session.GetString("UserId");
            if (string.IsNullOrEmpty(uid)) return RedirectToAction("Index", "Account");
            if (!long.TryParse(uid, out var userId)) return RedirectToAction("Index", "Account");

            var complaints = await _context.Complaints
                .Include(c => c.Booking).ThenInclude(b => b.Service)
                .Where(c => c.Booking.CustomerId == userId)
                .OrderByDescending(c => c.ComplaintId)
                .ToListAsync();

            return View(complaints);
        }

        // POST: /Customer/SubmitReview
        [HttpPost]
        public async Task<IActionResult> SubmitReview(long bookingId, int rating, string? comment)
        {
            if (!IsCustomer()) return Json(new { success = false, message = "B?n c?n ??ng nh?p v?i tài kho?n khách hàng." });

            var uid = HttpContext.Session.GetString("UserId");
            if (string.IsNullOrEmpty(uid) || !long.TryParse(uid, out var userId))
                return Json(new { success = false, message = "Không tìm th?y thông tin ng??i dùng." });

            if (rating < 1 || rating > 5) return Json(new { success = false, message = "Rating không h?p l?." });

            var booking = await _context.Bookings.FindAsync(bookingId);
            if (booking == null) return Json(new { success = false, message = "Không tìm th?y l?ch h?n." });
            if (booking.CustomerId != userId) return Json(new { success = false, message = "B?n không có quy?n ?ánh giá l?ch h?n này." });
            if (booking.Status != "completed") return Json(new { success = false, message = "Ch? có th? ?ánh giá các d?ch v? ?ã hoàn thành." });

            bool already = await _context.Reviews.AnyAsync(r => r.BookingId == bookingId);
            if (already) return Json(new { success = false, message = "L?ch h?n này ?ã ???c ?ánh giá." });

            var review = new Review
            {
                BookingId = bookingId,
                Rating = rating,
                Comment = comment
            };

            _context.Reviews.Add(review);
            await _context.SaveChangesAsync();

            // notify admins
            var customerName = HttpContext.Session.GetString("UserName");
            var service = await _context.Services.FindAsync(booking.ServiceId);
            var serviceName = service != null ? service.ServiceName : $"D?ch v? #{booking.ServiceId}";

            var admins = await _context.Users.Where(u => u.Role == "admin" && u.Status == "active").ToListAsync();
            foreach (var admin in admins)
            {
                _context.Notifications.Add(new Notification
                {
                    UserId = admin.UserId,
                    Message = $"? Khách hàng {customerName} ?ã g?i ?ánh giá cho {serviceName} (Mã l?ch #{booking.BookingId})",
                    IsRead = false
                });
            }

            if (admins.Any()) await _context.SaveChangesAsync();

            return Json(new { success = true });
        }

        // POST: /Customer/SubmitComplaint
        [HttpPost]
        public async Task<IActionResult> SubmitComplaint(long bookingId, string description)
        {
            if (!IsCustomer()) return Json(new { success = false, message = "B?n c?n ??ng nh?p v?i tài kho?n khách hàng." });

            var uid = HttpContext.Session.GetString("UserId");
            if (string.IsNullOrEmpty(uid) || !long.TryParse(uid, out var userId))
                return Json(new { success = false, message = "Không tìm th?y thông tin ng??i dùng." });

            if (string.IsNullOrWhiteSpace(description)) return Json(new { success = false, message = "N?i dung khi?u n?i không ???c r?ng." });

            var booking = await _context.Bookings.FindAsync(bookingId);
            if (booking == null) return Json(new { success = false, message = "Không tìm th?y l?ch h?n." });
            if (booking.CustomerId != userId) return Json(new { success = false, message = "B?n không có quy?n khi?u n?i l?ch h?n này." });
            if (booking.Status != "completed") return Json(new { success = false, message = "Ch? có th? khi?u n?i các d?ch v? ?ã hoàn thành." });

            // optional: allow multiple complaints but still create one
            var complaint = new Complaint
            {
                BookingId = bookingId,
                Description = description,
                Status = "pending"
            };

            _context.Complaints.Add(complaint);
            await _context.SaveChangesAsync();

            // notify admins
            var customerName = HttpContext.Session.GetString("UserName");
            var service = await _context.Services.FindAsync(booking.ServiceId);
            var serviceName = service != null ? service.ServiceName : $"D?ch v? #{booking.ServiceId}";

            var admins = await _context.Users.Where(u => u.Role == "admin" && u.Status == "active").ToListAsync();
            foreach (var admin in admins)
            {
                _context.Notifications.Add(new Notification
                {
                    UserId = admin.UserId,
                    Message = $"?? Khách hàng {customerName} g?i khi?u n?i cho {serviceName} (Mã l?ch #{booking.BookingId})",
                    IsRead = false
                });
            }

            if (admins.Any()) await _context.SaveChangesAsync();

            return Json(new { success = true });
        }
    }
}
