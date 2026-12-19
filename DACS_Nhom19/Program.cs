using DACS_Nhom19.Data;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using DACS_Nhom19.Options;
using DACS_Nhom19.Services.Scheduling;
using Microsoft.AspNetCore.DataProtection;
using DACS_Nhom19.Services.Attendance;
using Microsoft.AspNetCore.HttpOverrides;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;

var builder = WebApplication.CreateBuilder(args);
// Chỉ tin proxy nội bộ theo danh sách loopback mặc định; không tin header từ mọi IP.
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
});
var keyDirectory = Path.Combine(builder.Environment.ContentRootPath, "App_Data", "keys");
Directory.CreateDirectory(keyDirectory);
builder.Services.AddDataProtection().PersistKeysToFileSystem(new DirectoryInfo(keyDirectory));
builder.Services
    .AddOptions<ShiftApprovalOptions>()
    .Bind(builder.Configuration.GetSection(
        ShiftApprovalOptions.SectionName))
    .Validate(
        options =>
            options.MaxHoursPerDay > 0
            && options.MaxHoursPerWeek > 0
            && options.MinimumRestHours >= 0
            && options.RegistrationLeadMinutes >= 0,
        "Các ngưỡng kiểm tra đăng ký ca chưa hợp lệ.")
    .ValidateOnStart();

builder.Services.AddScoped<ShiftApprovalEvaluator>();

// Add services to the container.
builder.Services.AddControllersWithViews(options =>
{
    options.Filters.AddService<SchedulingWriteFilter>();
});

// DbContext
builder.Services.AddDbContext<ApplicationDbContext>(options =>
{
    if (builder.Configuration.GetValue<bool>("DiningDemo"))
        options.UseSqlite($"Data Source={Path.Combine(builder.Environment.ContentRootPath, "App_Data", builder.Configuration["DiningDemoFile"] ?? "dining-demo.db")}");
    else
        options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection"));
});

// Cookie Authentication
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login";
        options.AccessDeniedPath = "/Account/AccessDenied";
        options.LogoutPath = "/Account/Logout";
        options.Events.OnValidatePrincipal = async context =>
        {
            var db = context.HttpContext.RequestServices.GetRequiredService<ApplicationDbContext>();
            var id = context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
            var role = context.Principal?.FindFirstValue(ClaimTypes.Role);
            if (!int.TryParse(id, out var accountId) ||
                !await db.TaiKhoans.AnyAsync(x => x.MaTaiKhoan == accountId &&
                    x.TrangThai == "Hoạt động" && x.MaVaiTroNavigation.TenVaiTro == role))
            {
                context.RejectPrincipal();
                await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            }
        };
    });

builder.Services.AddAuthorization();

builder.Services
    .AddOptions<ShiftApprovalOptions>()
    .Bind(builder.Configuration.GetSection(
        ShiftApprovalOptions.SectionName))
    .Validate(
        options =>
            options.MaxHoursPerDay > 0 &&
            options.MaxHoursPerWeek > 0 &&
            options.MinimumRestHours >= 0 &&
            options.RegistrationLeadMinutes >= 0,
        "Cấu hình giới hạn đăng ký ca không hợp lệ.")
    .ValidateOnStart();

builder.Services.AddScoped<ShiftApprovalEvaluator>();
builder.Services.AddScoped<ShiftSchedulingService>();
builder.Services.AddScoped<SchedulingWriteFilter>();


builder.Services
    .AddOptions<AttendanceOptions>()
    .Bind(builder.Configuration.GetSection(
        AttendanceOptions.SectionName))
    .Validate(options =>
        options.QrLifetimeSeconds >= 30 &&
        options.QrLifetimeSeconds <= 300 &&
        options.CheckInEarlyMinutes >= 0 &&
        options.LanHttpPort >= 1 && options.LanHttpPort <= 65535 &&
        options.LateGraceMinutes >= 0 &&
        options.LateGraceMinutes <= 1440 &&
        options.CheckOutLateMinutes >= 0 &&
        options.ReconcileIntervalSeconds >= 10,
        "Cấu hình chấm công không hợp lệ.")
    .Validate(options =>
        string.IsNullOrWhiteSpace(options.PublicBaseUrl) ||
        (
            Uri.TryCreate(
                options.PublicBaseUrl,
                UriKind.Absolute,
                out var uri) &&
            (uri.Scheme == "http" || uri.Scheme == "https") &&
            string.IsNullOrEmpty(uri.Query) &&
            string.IsNullOrEmpty(uri.Fragment) &&
            string.IsNullOrEmpty(uri.UserInfo) &&
            uri.AbsolutePath == "/"
        ),
        "Attendance:PublicBaseUrl phải là địa chỉ gốc của website.")
    .ValidateOnStart();

builder.Services.AddScoped<AttendanceQrService>();
builder.Services.AddScoped<AttendanceService>();
builder.Services.AddHostedService<AttendanceWorker>();

var app = builder.Build();
app.UseForwardedHeaders();


if (app.Configuration.GetValue<bool>("DiningDemo") &&
    app.Configuration.GetValue("DiningDemoInitialize", true))
{
    await using var scope = app.Services.CreateAsyncScope();
    await DiningDemoSeeder.SeedAsync(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>());
    await ExtendedDemoSeeder.SeedAsync(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>());
}

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

// Bản phát triển cho phép điện thoại dùng HTTP nội bộ; bản triển khai vẫn ép HTTPS.
if (!app.Environment.IsDevelopment())
    app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();

// QUAN TRỌNG: phải có 2 dòng này
app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();
