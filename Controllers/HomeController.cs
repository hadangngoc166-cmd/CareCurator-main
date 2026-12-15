using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using CareCurator.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Hosting;
using System.IO;

namespace CareCurator.Controllers
{
    public class HomeController : Controller
    {
        private readonly ILogger<HomeController> _logger;
        private readonly CareCuratorContext _context;
        private readonly IWebHostEnvironment _env;

        public HomeController(ILogger<HomeController> logger, CareCuratorContext context, IWebHostEnvironment env)
        {
            _logger = logger;
            _context = context;
            _env = env;
        }

        public IActionResult Index()
        {
            return View("HomepageView");
        }

        public IActionResult Privacy()
        {
            return View("Privacy");
        }

        // Explicit routes so both /Home/Recruitment and /Recruitment hit this action.
        [HttpGet("Home/Recruitment")]
        [HttpGet("Recruitment")]
        public IActionResult Recruitment()
        {
            // Debug: confirm the action is reached
            System.Console.WriteLine("HomeController.Recruitment called");
            return View("RecruitmentView");
        }

        // GET: /Home/ApplyRecruitment - show recruitment application form
        [HttpGet("Home/ApplyRecruitment")]
        public IActionResult ApplyRecruitment(int? jobId, string jobTitle = null)
        {
            ViewBag.JobId = jobId;
            ViewBag.JobTitle = jobTitle;
            return View("ApplyRecruitmentView");
        }

        // POST: /Home/Apply - receive recruitment application via AJAX
        [HttpPost("Home/Apply")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Apply(string fullname, string email, string phone, int? jobId = null, string jobTitle = null, string coverLetter = null, IFormFile? cvFile = null)
        {
            if (string.IsNullOrWhiteSpace(fullname) || string.IsNullOrWhiteSpace(email))
            {
                return Json(new { success = false, message = "Vui lòng ?i?n ??y ?? h? tên và email." });
            }

            // basic duplicate check
            bool exists = await _context.RecruitmentApplications.AnyAsync(a => a.Email == email && a.Status == "pending");
            if (exists)
            {
                return Json(new { success = false, message = "B?n ?ã g?i ??n và ?ang ch? x? lý." });
            }

            var app = new RecruitmentApplication
            {
                FullName = fullname,
                Email = email,
                Phone = phone,
                Status = "pending"
            };

            _context.RecruitmentApplications.Add(app);
            await _context.SaveChangesAsync();

            string? cvUrl = null;
            if (cvFile != null && cvFile.Length > 0)
            {
                var uploads = Path.Combine(_env.WebRootPath ?? "wwwroot", "uploads");
                if (!Directory.Exists(uploads)) Directory.CreateDirectory(uploads);
                var ext = Path.GetExtension(cvFile.FileName);
                var fileName = "cv_" + System.Guid.NewGuid().ToString("N") + ext;
                var filePath = Path.Combine(uploads, fileName);
                using (var stream = System.IO.File.Create(filePath))
                {
                    await cvFile.CopyToAsync(stream);
                }
                cvUrl = "/uploads/" + fileName;
            }

            // notify admins
            var admins = await _context.Users.Where(u => u.Role == "admin" && u.Status == "active").ToListAsync();
            foreach (var admin in admins)
            {
                var message = $"??n tuy?n d?ng m?i t? {fullname} ({email}).";
                if (jobId.HasValue || !string.IsNullOrEmpty(jobTitle))
                {
                    message += $" V? trí: {(string.IsNullOrEmpty(jobTitle) ? ("#" + jobId) : jobTitle)}.";
                }
                if (!string.IsNullOrEmpty(coverLetter))
                {
                    // include short snippet of cover letter
                    var snippet = coverLetter.Length > 120 ? coverLetter.Substring(0, 120) + "..." : coverLetter;
                    message += $" Th?: \"{snippet}\"";
                }
                if (!string.IsNullOrEmpty(cvUrl))
                {
                    message += $" CV: {cvUrl}";
                }

                _context.Notifications.Add(new Notification
                {
                    UserId = admin.UserId,
                    Message = message,
                    IsRead = false
                });
            }

            if (admins.Any()) await _context.SaveChangesAsync();

            // After applicant submits, return success and tell client to navigate back to public recruitment page
            return Json(new { success = true, message = "G?i ??n thành công! Chúng tôi s? liên h? v?i b?n khi có c?p nh?t.", redirect = Url.Action("Recruitment", "Home") });
        }

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }
    }
}
