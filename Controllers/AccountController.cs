using CareCurator.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CareCurator.Controllers
{
    public class AccountController : Controller
    {
        private readonly CareCuratorContext _context;

        public AccountController(CareCuratorContext context)
        {
            _context = context;
        }

        // GET: /Account/Index  →  trang đăng nhập
        public IActionResult Index()
        {
            return View("LoginView");
        }

        // GET: /Account/Register  →  trang đăng ký
        public IActionResult Register()
        {
            return View("RegisterView");
        }

        // POST: /Account/Login
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(string email, string password)
        {
            if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
            {
                TempData["LoginError"] = "Vui lòng nhập đầy đủ email và mật khẩu.";
                return RedirectToAction("Index");
            }

            var user = await _context.Users
                .FirstOrDefaultAsync(u => u.Email == email && u.Status == "active");

            bool passwordMatches = false;

            if (user != null && !string.IsNullOrEmpty(user.PasswordHash))
            {
                try
                {
                    // Try verify with BCrypt
                    passwordMatches = BCrypt.Net.BCrypt.Verify(password, user.PasswordHash);
                }
                catch (BCrypt.Net.SaltParseException)
                {
                    // Legacy or invalid hash format stored in DB. Try plaintext comparison as a fallback.
                    if (password == user.PasswordHash)
                    {
                        // Re-hash plaintext password and update DB to use bcrypt
                        user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(password);
                        _context.Users.Update(user);
                        await _context.SaveChangesAsync();
                        passwordMatches = true;
                    }
                    else
                    {
                        passwordMatches = false;
                    }
                }
            }

            if (user == null || !passwordMatches)
            {
                TempData["LoginError"] = "Email hoặc mật khẩu không đúng.";
                return RedirectToAction("Index");
            }

            // Lưu thông tin session
            HttpContext.Session.SetString("UserId", user.UserId.ToString());
            HttpContext.Session.SetString("UserName", user.FullName);
            HttpContext.Session.SetString("UserRole", user.Role);

            // Điều hướng theo role
            return user.Role switch
            {
                "admin"    => RedirectToAction("Dashboard", "Admin"),
                "employee" => RedirectToAction("Dashboard", "Employee"),
                _          => RedirectToAction("Index", "Home")
            };
        }

        // POST: /Account/RegisterUser
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RegisterUser(string fullname, string email, string phone, string password, string confirmPassword)
        {
            if (password != confirmPassword)
            {
                TempData["RegisterError"] = "Mật khẩu không khớp.";
                return RedirectToAction("Register");
            }

            bool emailExists = await _context.Users.AnyAsync(u => u.Email == email);
            if (emailExists)
            {
                TempData["RegisterError"] = "Email đã được sử dụng.";
                return RedirectToAction("Register");
            }

            var newUser = new User
            {
                FullName     = fullname,
                Email        = email,
                PasswordHash = BCrypt.Net.BCrypt.HashPassword(password),
                Role         = "customer",
                Status       = "active",
                CreatedAt    = DateTime.Now
            };

            _context.Users.Add(newUser);
            await _context.SaveChangesAsync();

            TempData["RegisterSuccess"] = $"Tạo tài khoản thành công! Chào mừng {fullname}";
            return RedirectToAction("Index");
        }

        // GET: /Account/Logout
        public IActionResult Logout()
        {
            HttpContext.Session.Clear();
            return RedirectToAction("Index", "Home");
        }
    }
}
