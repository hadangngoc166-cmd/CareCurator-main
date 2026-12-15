using CareCurator.Models;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// MVC
builder.Services.AddControllersWithViews();

// ✅ ĐÃ ĐỔI: Dùng SQL Server thay vì MySQL
builder.Services.AddDbContext<CareCuratorContext>(options =>
{
    var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
    options.UseSqlServer(connectionString);
});

// Session (dùng cho đăng nhập đơn giản)
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(options =>
{
    options.IdleTimeout        = TimeSpan.FromMinutes(60);
    options.Cookie.HttpOnly    = true;
    options.Cookie.IsEssential = true;
    options.Cookie.SecurePolicy = Microsoft.AspNetCore.Http.CookieSecurePolicy.SameAsRequest;
});

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();

// Force charset utf-8 on HTML responses to avoid encoding issues in some clients
app.Use(async (context, next) =>
{
    // let pipeline run and then adjust header if it's an HTML response
    await next();

    try
    {
        if (context.Response.ContentType != null && context.Response.ContentType.Contains("text/html", StringComparison.OrdinalIgnoreCase))
        {
            if (!context.Response.ContentType.Contains("charset", StringComparison.OrdinalIgnoreCase))
            {
                context.Response.ContentType = context.Response.ContentType + "; charset=utf-8";
            }
        }
    }
    catch
    {
        // ignore
    }
});

app.UseRouting();

// Session phải đứng trước Authorization
app.UseSession();

app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();
