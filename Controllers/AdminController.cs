using CareCurator.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Hosting;
using System.IO;

namespace CareCurator.Controllers
{
    public class AdminController : Controller
    {
        private readonly CareCuratorContext _context;
        private readonly IWebHostEnvironment _env;

        public AdminController(CareCuratorContext context, IWebHostEnvironment env)
        {
            _context = context;
            _env = env;
        }

        // helper to send an in-app notification
        private async Task NotifyUserAsync(long userId, string message)
        {
            if (userId <= 0 || string.IsNullOrWhiteSpace(message)) return;
            _context.Notifications.Add(new Notification
            {
                UserId = userId,
                Message = message,
                IsRead = false
            });
            await _context.SaveChangesAsync();
        }

        // ── Kiểm tra quyền ──────────────────────────────────────────────────────
        private bool IsAdmin() =>
            HttpContext.Session.GetString("UserRole") == "admin";

        private IActionResult Unauthorized() =>
            RedirectToAction("Index", "Account");

        // ════════════════════════════════════════════════════════════════════════
        // DASHBOARD
        // ════════════════════════════════════════════════════════════════════════
        public async Task<IActionResult> Dashboard()
        {
            if (!IsAdmin()) return Unauthorized();

            ViewData["UserName"]        = HttpContext.Session.GetString("UserName");
            ViewData["TotalUsers"]      = await _context.Users.CountAsync();
            ViewData["TotalBookings"]   = await _context.Bookings.CountAsync();
            ViewData["PendingBookings"] = await _context.Bookings.CountAsync(b => b.Status == "pending");
            ViewData["TotalServices"]   = await _context.Services.CountAsync();
            ViewData["TotalRevenue"]    = await _context.Bookings
                .Where(b => b.Status == "completed")
                .Include(b => b.Service)
                .SumAsync(b => (decimal?)b.Service.Price) ?? 0;
            ViewData["TotalComplaints"] = await _context.Complaints.CountAsync(c => c.Status == "pending");
            ViewData["TotalEmployees"]  = await _context.Users.CountAsync(u => u.Role == "employee");

            var recentBookings = await _context.Bookings
                .Include(b => b.Customer)
                .Include(b => b.Service)
                .Include(b => b.Employee)
                .OrderByDescending(b => b.BookingDatetime)
                .Take(10)
                .ToListAsync();

            return View(recentBookings);
        }

        // ════════════════════════════════════════════════════════════════════════
        // QUẢN LÝ NGƯỜI DÙNG
        // ════════════════════════════════════════════════════════════════════════
        public async Task<IActionResult> Users(string? search, string? role, string? status)
        {
            if (!IsAdmin()) return Unauthorized();

            var query = _context.Users.AsQueryable();

            if (!string.IsNullOrEmpty(search))
                query = query.Where(u => u.FullName.Contains(search) || u.Email.Contains(search));
            if (!string.IsNullOrEmpty(role))
                query = query.Where(u => u.Role == role);
            if (!string.IsNullOrEmpty(status))
                query = query.Where(u => u.Status == status);

            ViewData["Search"] = search;
            ViewData["Role"]   = role;
            ViewData["Status"] = status;

            var users = await query.OrderByDescending(u => u.CreatedAt).ToListAsync();
            return View(users);
        }

        // POST: /Admin/UpdateUserStatus
        [HttpPost]
        public async Task<IActionResult> UpdateUserStatus(long userId, string status)
        {
            if (!IsAdmin()) return Json(new { success = false });

            var user = await _context.Users.FindAsync(userId);
            if (user == null) return Json(new { success = false, message = "Không tìm thấy người dùng." });

            user.Status = status;
            await _context.SaveChangesAsync();

            // notify the user about status change
            await NotifyUserAsync(userId, $"Tài khoản của bạn đã được thay đổi trạng thái thành: {status}.");

            return Json(new { success = true });
        }

        // POST: /Admin/UpdateUserRole
        [HttpPost]
        public async Task<IActionResult> UpdateUserRole(long userId, string role)
        {
            if (!IsAdmin())
            {
                return Json(new { success = false, message = "Bạn cần quyền admin để thay đổi vai trò." });
            }

            var allowed = new[] { "customer", "employee", "admin" };
            if (string.IsNullOrEmpty(role) || !allowed.Contains(role))
            {
                return Json(new { success = false, message = "Vai trò không hợp lệ." });
            }

            var user = await _context.Users.FindAsync(userId);
            if (user == null) return Json(new { success = false, message = "Không tìm thấy người dùng." });

            // prevent demoting the last admin
            if (user.Role == "admin" && role != "admin")
            {
                var adminCount = await _context.Users.CountAsync(u => u.Role == "admin" && u.Status == "active");
                if (adminCount <= 1)
                {
                    return Json(new { success = false, message = "Không thể thay đổi vai trò. Cần ít nhất một tài khoản admin hoạt động." });
                }
            }

            user.Role = role;
            await _context.SaveChangesAsync();

            // notify the user about role change
            await NotifyUserAsync(userId, $"Vai trò của bạn đã được cập nhật: {role}.");

            return Json(new { success = true });
        }

        // POST: /Admin/DeleteUser
        [HttpPost]
        public async Task<IActionResult> DeleteUser(long userId)
        {
            if (!IsAdmin()) return Json(new { success = false });

            var user = await _context.Users.FindAsync(userId);
            if (user == null) return Json(new { success = false, message = "Không tìm thấy người dùng." });

            using (var tx = await _context.Database.BeginTransactionAsync())
            {
                try
                {
                    // remove employee profile if exists
                    var profile = await _context.EmployeeProfiles.FindAsync(userId);
                    if (profile != null)
                    {
                        _context.EmployeeProfiles.Remove(profile);
                    }

                    // remove notifications for the user
                    var notes = _context.Notifications.Where(n => n.UserId == userId);
                    if (await notes.AnyAsync()) _context.Notifications.RemoveRange(notes);

                    // remove recruitment applications that belong to this user's email (if any)
                    if (!string.IsNullOrEmpty(user.Email))
                    {
                        var apps = _context.RecruitmentApplications.Where(a => a.Email == user.Email);
                        if (await apps.AnyAsync()) _context.RecruitmentApplications.RemoveRange(apps);
                    }

                    // Optionally remove bookings where this user is employee or customer
                    var customerBookings = _context.Bookings.Where(b => b.CustomerId == userId);
                    if (await customerBookings.AnyAsync()) _context.Bookings.RemoveRange(customerBookings);
                    var employeeBookings = _context.Bookings.Where(b => b.EmployeeId == userId);
                    if (await employeeBookings.AnyAsync()) _context.Bookings.RemoveRange(employeeBookings);

                    // finally remove user
                    _context.Users.Remove(user);

                    await _context.SaveChangesAsync();
                    await tx.CommitAsync();
                    return Json(new { success = true });
                }
                catch (Exception ex)
                {
                    await tx.RollbackAsync();
                    return Json(new { success = false, message = "Lỗi khi xóa người dùng: " + ex.Message });
                }
            }
        }

        // ════════════════════════════════════════════════════════════════════════
        // QUẢN LÝ LỊCH HẸN
        // ════════════════════════════════════════════════════════════════════════
        public async Task<IActionResult> Bookings(string? status, string? search, DateTime? fromDate, DateTime? toDate)
        {
            if (!IsAdmin()) return Unauthorized();

            var query = _context.Bookings
                .Include(b => b.Customer)
                .Include(b => b.Service)
                .Include(b => b.Employee)
                .AsQueryable();

            if (!string.IsNullOrEmpty(status))
                query = query.Where(b => b.Status == status);
            if (!string.IsNullOrEmpty(search))
                query = query.Where(b => b.Customer.FullName.Contains(search) || b.Address.Contains(search));
            if (fromDate.HasValue)
                query = query.Where(b => b.BookingDatetime >= fromDate.Value);
            if (toDate.HasValue)
                query = query.Where(b => b.BookingDatetime <= toDate.Value.AddDays(1));

            ViewData["StatusFilter"] = status;
            ViewData["Search"]       = search;
            ViewData["FromDate"]     = fromDate?.ToString("yyyy-MM-dd");
            ViewData["ToDate"]       = toDate?.ToString("yyyy-MM-dd");

            var bookings = await query.OrderByDescending(b => b.BookingDatetime).ToListAsync();
            return View(bookings);
        }

        // POST: /Admin/UpdateBookingStatus
        [HttpPost]
        public async Task<IActionResult> UpdateBookingStatus(long bookingId, string status)
        {
            if (!IsAdmin()) return Json(new { success = false });

            var booking = await _context.Bookings.FindAsync(bookingId);
            if (booking == null) return Json(new { success = false, message = "Không tìm thấy lịch hẹn." });

            booking.Status = status;
            await _context.SaveChangesAsync();

            // notify customer
            try
            {
                await NotifyUserAsync(booking.CustomerId, $"Lịch hẹn #{booking.BookingId} của bạn đã thay đổi trạng thái thành: {status}.");
            }
            catch { }

            return Json(new { success = true });
        }

        // POST: /Admin/AssignEmployee
        [HttpPost]
        public async Task<IActionResult> AssignEmployee(long bookingId, long employeeId)
        {
            if (!IsAdmin()) return Json(new { success = false });

            var booking = await _context.Bookings.FindAsync(bookingId);
            if (booking == null) return Json(new { success = false, message = "Không tìm thấy lịch hẹn." });

            var employee = await _context.Users.FindAsync(employeeId);
            if (employee == null || employee.Role != "employee")
                return Json(new { success = false, message = "Nhân viên không hợp lệ." });

            booking.EmployeeId = employeeId;
            booking.Status     = "confirmed";
            await _context.SaveChangesAsync();

            // notify assigned employee
            try
            {
                await NotifyUserAsync(employeeId, $"Bạn đã được phân công lịch hẹn #{booking.BookingId} vào {booking.BookingDatetime:dd/MM/yyyy HH:mm}.");
            }
            catch { }

            // notify customer
            try
            {
                await NotifyUserAsync(booking.CustomerId, $"Lịch hẹn #{booking.BookingId} đã được phân công nhân viên {employee.FullName}.");
            }
            catch { }

            return Json(new { success = true });
        }

        // ════════════════════════════════════════════════════════════════════════
        // QUẢN LÝ DỊCH VỤ
        // ════════════════════════════════════════════════════════════════════════
        public async Task<IActionResult> Services()
        {
            if (!IsAdmin()) return Unauthorized();

            var services = await _context.Services.ToListAsync();
            return View(services);
        }

        [HttpPost]
        public async Task<IActionResult> CreateService(string serviceName, string? description, decimal price, int durationMinutes, IFormFile? imageFile, string? imageUrl)
        {
            if (!IsAdmin()) return Json(new { success = false });

            if (string.IsNullOrWhiteSpace(serviceName) || price <= 0 || durationMinutes <= 0)
                return Json(new { success = false, message = "Dữ liệu không hợp lệ." });

            var service = new Service
            {
                ServiceName = serviceName,
                Description = description,
                Price = price,
                DurationMinutes = durationMinutes
            };

            // Handle upload
            if (imageFile != null && imageFile.Length > 0)
            {
                var uploads = Path.Combine(_env.WebRootPath ?? "wwwroot", "uploads");
                if (!Directory.Exists(uploads)) Directory.CreateDirectory(uploads);
                var ext = Path.GetExtension(imageFile.FileName);
                var fileName = Guid.NewGuid().ToString("N") + ext;
                var filePath = Path.Combine(uploads, fileName);
                using (var stream = System.IO.File.Create(filePath))
                {
                    await imageFile.CopyToAsync(stream);
                }
                service.ImageUrl = "/uploads/" + fileName;
            }
            else if (!string.IsNullOrEmpty(imageUrl))
            {
                service.ImageUrl = imageUrl;
            }

            _context.Services.Add(service);
            await _context.SaveChangesAsync();
            return Json(new { success = true, serviceId = service.ServiceId });
        }

        [HttpPost]
        public async Task<IActionResult> UpdateService(long serviceId, string serviceName, string? description, decimal price, int durationMinutes, IFormFile? imageFile, string? imageUrl)
        {
            if (!IsAdmin()) return Json(new { success = false });

            var service = await _context.Services.FindAsync(serviceId);
            if (service == null) return Json(new { success = false, message = "Không tìm thấy dịch vụ." });

            service.ServiceName = serviceName;
            service.Description = description;
            service.Price = price;
            service.DurationMinutes = durationMinutes;

            if (imageFile != null && imageFile.Length > 0)
            {
                var uploads = Path.Combine(_env.WebRootPath ?? "wwwroot", "uploads");
                if (!Directory.Exists(uploads)) Directory.CreateDirectory(uploads);
                var ext = Path.GetExtension(imageFile.FileName);
                var fileName = Guid.NewGuid().ToString("N") + ext;
                var filePath = Path.Combine(uploads, fileName);
                using (var stream = System.IO.File.Create(filePath))
                {
                    await imageFile.CopyToAsync(stream);
                }
                service.ImageUrl = "/uploads/" + fileName;
            }
            else if (!string.IsNullOrEmpty(imageUrl))
            {
                service.ImageUrl = imageUrl;
            }

            await _context.SaveChangesAsync();
            return Json(new { success = true });
        }

        [HttpPost]
        public async Task<IActionResult> DeleteService(long serviceId)
        {
            if (!IsAdmin()) return Json(new { success = false });

            var service = await _context.Services.FindAsync(serviceId);
            if (service == null) return Json(new { success = false, message = "Không tìm thấy dịch vụ." });

            bool hasBookings = await _context.Bookings.AnyAsync(b => b.ServiceId == serviceId);
            if (hasBookings)
                return Json(new { success = false, message = "Không thể xóa dịch vụ đang có lịch hẹn." });

            _context.Services.Remove(service);
            await _context.SaveChangesAsync();

            // notify admins that service removed
            var admins = await _context.Users.Where(u => u.Role == "admin" && u.Status == "active").ToListAsync();
            foreach (var a in admins)
            {
                try { await NotifyUserAsync(a.UserId, $"Dịch vụ '{service.ServiceName}' đã bị xóa bởi admin."); } catch { }
            }

            return Json(new { success = true });
        }

        // ════════════════════════════════════════════════════════════════════════
        // QUẢN LÝ NHÂN VIÊN
        // ════════════════════════════════════════════════════════════════════════
        public async Task<IActionResult> Employees()
        {
            if (!IsAdmin()) return Unauthorized();

            var employees = await _context.Users
                .Where(u => u.Role == "employee")
                .Include(u => u.EmployeeProfile)
                .OrderByDescending(u => u.CreatedAt)
                .ToListAsync();

            return View(employees);
        }

        [HttpPost]
        public async Task<IActionResult> UpdateEmployeeProfile(long userId, int experienceYears, string? skills, bool isAvailable)
        {
            if (!IsAdmin()) return Json(new { success = false });

            var profile = await _context.EmployeeProfiles.FindAsync(userId);
            if (profile == null)
            {
                profile = new EmployeeProfile { EmployeeId = userId };
                _context.EmployeeProfiles.Add(profile);
            }

            profile.ExperienceYears = experienceYears;
            profile.Skills          = skills;
            profile.IsAvailable     = isAvailable;

            await _context.SaveChangesAsync();
            return Json(new { success = true });
        }

        // ════════════════════════════════════════════════════════════════════════
        // KHIẾU NẠI
        // ════════════════════════════════════════════════════════════════════════
        public async Task<IActionResult> Complaints(string? status)
        {
            if (!IsAdmin()) return Unauthorized();

            var query = _context.Complaints
                .Include(c => c.Booking)
                    .ThenInclude(b => b.Customer)
                .Include(c => c.Booking)
                    .ThenInclude(b => b.Service)
                .AsQueryable();

            if (!string.IsNullOrEmpty(status))
                query = query.Where(c => c.Status == status);

            ViewData["StatusFilter"] = status;

            var complaints = await query.OrderByDescending(c => c.ComplaintId).ToListAsync();
            return View(complaints);
        }

        [HttpPost]
        public async Task<IActionResult> UpdateComplaintStatus(long complaintId, string status)
        {
            if (!IsAdmin()) return Json(new { success = false });

            var complaint = await _context.Complaints.FindAsync(complaintId);
            if (complaint == null) return Json(new { success = false, message = "Không tìm thấy khiếu nại." });

            complaint.Status = status;
            await _context.SaveChangesAsync();
            return Json(new { success = true });
        }

        // ════════════════════════════════════════════════════════════════════════
        // ĐÁNH GIÁ
        // ════════════════════════════════════════════════════════════════════════
        public async Task<IActionResult> Reviews(int? minRating, int? maxRating)
        {
            if (!IsAdmin()) return Unauthorized();

            var query = _context.Reviews
                .Include(r => r.Booking)
                    .ThenInclude(b => b.Customer)
                .Include(r => r.Booking)
                    .ThenInclude(b => b.Service)
                .AsQueryable();

            if (minRating.HasValue) query = query.Where(r => r.Rating >= minRating.Value);
            if (maxRating.HasValue) query = query.Where(r => r.Rating <= maxRating.Value);

            ViewData["MinRating"] = minRating;
            ViewData["MaxRating"] = maxRating;

            var reviews = await query.OrderByDescending(r => r.ReviewId).ToListAsync();
            return View(reviews);
        }

        [HttpPost]
        public async Task<IActionResult> DeleteReview(long reviewId)
        {
            if (!IsAdmin()) return Json(new { success = false });

            var review = await _context.Reviews.FindAsync(reviewId);
            if (review == null) return Json(new { success = false, message = "Không tìm thấy đánh giá." });

            _context.Reviews.Remove(review);
            await _context.SaveChangesAsync();
            return Json(new { success = true });
        }

        // ════════════════════════════════════════════════════════════════════════
        // ĐƠN TUYỂN DỤNG
        // ════════════════════════════════════════════════════════════════════════
        public async Task<IActionResult> Recruitment(string? status)
        {
            if (!IsAdmin()) return Unauthorized();

            var query = _context.RecruitmentApplications.AsQueryable();
            if (!string.IsNullOrEmpty(status))
                query = query.Where(a => a.Status == status);

            ViewData["StatusFilter"] = status;
            var apps = await query.OrderByDescending(a => a.ApplicationId).ToListAsync();
            return View(apps);
        }

        [HttpPost]
        public async Task<IActionResult> UpdateRecruitmentStatus(long applicationId, string status)
        {
            if (!IsAdmin()) return Json(new { success = false });

            var app = await _context.RecruitmentApplications.FindAsync(applicationId);
            if (app == null) return Json(new { success = false, message = "Không tìm thấy đơn." });

            app.Status = status;

            // Nếu duyệt → tạo tài khoản nhân viên mới
            if (status == "approved")
            {
                bool exists = await _context.Users.AnyAsync(u => u.Email == app.Email);
                if (!exists)
                {
                    // generate a temporary password
                    var tempPassword = "CareCurator@" + new Random().Next(1000, 9999);

                    var newEmployee = new User
                    {
                        FullName     = app.FullName,
                        Email        = app.Email,
                        PasswordHash = BCrypt.Net.BCrypt.HashPassword(tempPassword),
                        Role         = "employee",
                        Status       = "active",
                        CreatedAt    = DateTime.Now
                    };
                    _context.Users.Add(newEmployee);
                    await _context.SaveChangesAsync();

                    // create a basic employee profile
                    var profile = new EmployeeProfile
                    {
                        EmployeeId = newEmployee.UserId,
                        ExperienceYears = 0,
                        Skills = null,
                        IsAvailable = true
                    };
                    _context.EmployeeProfiles.Add(profile);

                    // notify the new employee (in-app) with temporary credentials
                    _context.Notifications.Add(new Notification
                    {
                        UserId = newEmployee.UserId,
                        Message = $"Tài khoản nhân viên đã được tạo. Email: {newEmployee.Email}, Mật khẩu tạm: {tempPassword}. Vui lòng đổi mật khẩu sau khi đăng nhập.",
                        IsRead = false
                    });
                }
            }

            await _context.SaveChangesAsync();
            return Json(new { success = true });
        }

        // ════════════════════════════════════════════════════════════════════════
        // THÔNG BÁO
        // ════════════════════════════════════════════════════════════════════════
        public async Task<IActionResult> Notifications()
        {
            if (!IsAdmin()) return Unauthorized();

            var notifications = await _context.Notifications
                .Include(n => n.User)
                .OrderByDescending(n => n.NotificationId)
                .ToListAsync();

            return View(notifications);
        }

        [HttpPost]
        public async Task<IActionResult> SendNotification(long userId, string message)
        {
            if (!IsAdmin()) return Json(new { success = false });

            if (string.IsNullOrWhiteSpace(message))
                return Json(new { success = false, message = "Nội dung thông báo không được rỗng." });

            var notification = new Notification
            {
                UserId  = userId,
                Message = message,
                IsRead  = false
            };

            _context.Notifications.Add(notification);
            await _context.SaveChangesAsync();
            return Json(new { success = true });
        }

        [HttpPost]
        public async Task<IActionResult> BroadcastNotification(string message)
        {
            if (!IsAdmin()) return Json(new { success = false });

            if (string.IsNullOrWhiteSpace(message))
                return Json(new { success = false, message = "Nội dung thông báo không được rỗng." });

            var users = await _context.Users.Where(u => u.Status == "active").ToListAsync();
            foreach (var user in users)
            {
                _context.Notifications.Add(new Notification
                {
                    UserId  = user.UserId,
                    Message = message,
                    IsRead  = false
                });
            }

            await _context.SaveChangesAsync();
            return Json(new { success = true, count = users.Count });
        }

        // ════════════════════════════════════════════════════════════════════════
        // BÁO CÁO / THỐNG KÊ
        // ════════════════════════════════════════════════════════════════════════
        public async Task<IActionResult> Reports()
        {
            if (!IsAdmin()) return Unauthorized();

            // Doanh thu theo tháng (6 tháng gần nhất)
            var sixMonthsAgo = DateTime.Now.AddMonths(-6);
            var revenueByMonth = await _context.Bookings
                .Where(b => b.Status == "completed" && b.BookingDatetime >= sixMonthsAgo)
                .Include(b => b.Service)
                .GroupBy(b => new { b.BookingDatetime.Year, b.BookingDatetime.Month })
                .Select(g => new
                {
                    Year    = g.Key.Year,
                    Month   = g.Key.Month,
                    Revenue = g.Sum(b => b.Service.Price),
                    Count   = g.Count()
                })
                .OrderBy(g => g.Year).ThenBy(g => g.Month)
                .ToListAsync();

            // Top dịch vụ được đặt nhiều nhất
            var topServices = await _context.Bookings
                .Include(b => b.Service)
                .GroupBy(b => new { b.ServiceId, b.Service.ServiceName })
                .Select(g => new { ServiceName = g.Key.ServiceName, Count = g.Count() })
                .OrderByDescending(g => g.Count)
                .Take(5)
                .ToListAsync();

            // Top nhân viên có rating cao nhất
            var topEmployees = await _context.Users
                .Where(u => u.Role == "employee")
                .Include(u => u.EmployeeProfile)
                .OrderByDescending(u => u.EmployeeProfile != null ? u.EmployeeProfile.Rating : 0)
                .Take(5)
                .ToListAsync();

            // Tỉ lệ trạng thái lịch hẹn
            var bookingStats = await _context.Bookings
                .GroupBy(b => b.Status)
                .Select(g => new { Status = g.Key, Count = g.Count() })
                .ToListAsync();

            ViewData["RevenueByMonth"] = revenueByMonth;
            ViewData["TopServices"]    = topServices;
            ViewData["TopEmployees"]   = topEmployees;
            ViewData["BookingStats"]   = bookingStats;
            ViewData["TotalRevenue"]   = revenueByMonth.Sum(r => (decimal)r.Revenue);

            return View();
        }

        // ════════════════════════════════════════════════════════════════════════
        // GET dữ liệu API cho Charts (AJAX)
        // ════════════════════════════════════════════════════════════════════════
        [HttpGet]
        public async Task<IActionResult> GetRevenueData()
        {
            if (!IsAdmin()) return Json(new { success = false });

            var sixMonthsAgo = DateTime.Now.AddMonths(-6);
            var data = await _context.Bookings
                .Where(b => b.Status == "completed" && b.BookingDatetime >= sixMonthsAgo)
                .Include(b => b.Service)
                .GroupBy(b => new { b.BookingDatetime.Year, b.BookingDatetime.Month })
                .Select(g => new
                {
                    label   = g.Key.Month + "/" + g.Key.Year,
                    revenue = g.Sum(b => b.Service.Price),
                    count   = g.Count()
                })
                .OrderBy(g => g.label)
                .ToListAsync();

            return Json(data);
        }

        [HttpGet]
        public async Task<IActionResult> GetEmployeesForAssign()
        {
            if (!IsAdmin()) return Json(new { success = false });

            var employees = await _context.Users
                .Where(u => u.Role == "employee" && u.Status == "active")
                .Include(u => u.EmployeeProfile)
                .Select(u => new
                {
                    id          = u.UserId,
                    name        = u.FullName,
                    isAvailable = u.EmployeeProfile != null ? u.EmployeeProfile.IsAvailable : true
                })
                .ToListAsync();

            return Json(employees);
        }

        [HttpPost]
        public async Task<IActionResult> DeleteNotification(long notificationId)
        {
            if (!IsAdmin()) return Json(new { success = false });

            var n = await _context.Notifications.FindAsync(notificationId);
            if (n == null) return Json(new { success = false, message = "Không tìm thấy thông báo." });

            _context.Notifications.Remove(n);
            await _context.SaveChangesAsync();
            return Json(new { success = true });
        }

        [HttpPost]
        public async Task<IActionResult> DeleteReadNotifications()
        {
            if (!IsAdmin()) return Json(new { success = false });

            var toDelete = _context.Notifications.Where(n => n.IsRead);
            _context.Notifications.RemoveRange(toDelete);
            var count = await _context.SaveChangesAsync();
            return Json(new { success = true, deleted = count });
        }

        [HttpPost]
        public async Task<IActionResult> DeleteAllNotifications()
        {
            if (!IsAdmin()) return Json(new { success = false });

            var all = _context.Notifications;
            _context.Notifications.RemoveRange(all);
            var deleted = await _context.SaveChangesAsync();
            return Json(new { success = true, deleted });
        }

        [HttpPost]
        public async Task<IActionResult> MarkNotificationRead(long notificationId)
        {
            if (!IsAdmin()) return Json(new { success = false });

            var n = await _context.Notifications.FindAsync(notificationId);
            if (n == null) return Json(new { success = false, message = "Không tìm thấy thông báo." });

            if (!n.IsRead)
            {
                n.IsRead = true;
                await _context.SaveChangesAsync();
            }

            return Json(new { success = true });
        }

        [HttpPost]
        public async Task<IActionResult> ProcessNotification(long notificationId)
        {
            if (!IsAdmin()) return Json(new { success = false });

            var n = await _context.Notifications.FindAsync(notificationId);
            if (n == null) return Json(new { success = false, message = "Không tìm thấy thông báo." });

            n.IsRead = true;
            if (!string.IsNullOrEmpty(n.Message) && !n.Message.Contains("(Đã xử lý)"))
            {
                n.Message = n.Message + " (Đã xử lý)";
            }

            await _context.SaveChangesAsync();
            return Json(new { success = true });
        }
    }
}
