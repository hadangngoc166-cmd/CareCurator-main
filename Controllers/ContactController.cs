using Microsoft.AspNetCore.Mvc;

namespace CareCurator.Controllers
{
    public class ContactController : Controller
    {
        // GET: /Contact
        public IActionResult Index()
        {
            return View("ContactView");
        }

        // POST: /Contact/Send  —  xử lý form liên hệ
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Send(string fullname, string phone, string email, string message)
        {
            if (string.IsNullOrWhiteSpace(fullname) || string.IsNullOrWhiteSpace(message))
            {
                TempData["ContactError"] = "Vui lòng điền đầy đủ họ tên và nội dung.";
                return RedirectToAction("Index");
            }

            // TODO: tích hợp gửi email thật (SMTP / SendGrid) ở đây
            // Ví dụ: await _emailService.SendAsync(email, fullname, message);

            TempData["ContactSuccess"] = $"Cảm ơn {fullname}! Chúng tôi sẽ phản hồi trong thời gian sớm nhất.";
            return RedirectToAction("Index");
        }
    }
}
