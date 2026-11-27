using DACS_Nhom19.Data;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using DACS_Nhom19.Options;
using DACS_Nhom19.Services.Scheduling;
using Microsoft.AspNetCore.DataProtection;

var builder = WebApplication.CreateBuilder(args);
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
        options.UseSqlite($"Data Source={Path.Combine(builder.Environment.ContentRootPath, "App_Data", "dining-demo.db")}");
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


var app = builder.Build();

if (app.Configuration.GetValue<bool>("DiningDemo"))
{
    await using var scope = app.Services.CreateAsyncScope();
    await DiningDemoSeeder.SeedAsync(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>());
}

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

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
