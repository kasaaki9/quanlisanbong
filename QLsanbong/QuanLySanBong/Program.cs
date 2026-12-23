using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using System.Threading.RateLimiting;
using QuanLySanBong.Models;
using QuanLySanBong.Data;
using QuanLySanBong.Services;
var builder = WebApplication.CreateBuilder(args);
// Local-only settings stay out of production. Re-add the standard higher-priority
// providers afterward so environment variables and command-line settings win.
if (builder.Environment.IsDevelopment())
{
    builder.Configuration.AddJsonFile("appsettings.Local.json", optional: true, reloadOnChange: true);
    builder.Configuration.AddEnvironmentVariables();
    builder.Configuration.AddCommandLine(args);
}

var defaultConnection = builder.Configuration.GetConnectionString("DefaultConnection");
if (string.IsNullOrWhiteSpace(defaultConnection))
    throw new InvalidOperationException("Missing ConnectionStrings:DefaultConnection. Configure it through the local settings file or the host's environment variables.");

// Add services to the container.
builder.Services.AddControllersWithViews();
builder.Services.AddScoped<AdminAiAnalyticsService>();
builder.Services.AddScoped<BookingAvailabilityService>();
builder.Services.AddScoped<TimelineService>();
builder.Services.AddHttpClient<PayOSPaymentService>();
builder.Services.AddSingleton<SePayPaymentService>();
builder.Services.AddSingleton<BookingAutomationMonitor>();
builder.Services.AddHostedService<BookingAutomationService>();
var autoStartOllama = builder.Configuration.GetValue<bool?>("Ollama:AutoStart")
    ?? builder.Environment.IsDevelopment();
if (autoStartOllama)
    builder.Services.AddHostedService<OllamaServerService>();
builder.Services.AddHttpClient("Ollama", client =>
{
    client.BaseAddress = new Uri(builder.Configuration["Ollama:BaseUrl"] ?? "http://localhost:11434/");
    client.Timeout = TimeSpan.FromMinutes(3);
});
builder.Services.AddHttpClient("CloudAI", client =>
{
    client.Timeout = TimeSpan.FromSeconds(15);
});
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("support-chat", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 10,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0,
            AutoReplenishment = true
        }));
    options.AddPolicy("admin-ai-copilot", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 10,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0,
            AutoReplenishment = true
        }));
});

builder.Services
    .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login";
        options.AccessDeniedPath = "/Account/Login";
        options.Cookie.HttpOnly = true;
        options.Cookie.IsEssential = true;
        options.ExpireTimeSpan = TimeSpan.FromHours(8);
        options.SlidingExpiration = true;
    });

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(defaultConnection));

var app = builder.Build();
var forwardedHeadersOptions = new ForwardedHeadersOptions
{
    ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto
};
forwardedHeadersOptions.KnownNetworks.Clear();
forwardedHeadersOptions.KnownProxies.Clear();
app.UseForwardedHeaders(forwardedHeadersOptions);
if (app.Environment.IsProduction())
{
    var bootstrapUsername = builder.Configuration["BootstrapAdmin:Username"]?.Trim();
    var bootstrapPassword = builder.Configuration["BootstrapAdmin:Password"];
    if (!string.IsNullOrWhiteSpace(bootstrapUsername) && !string.IsNullOrWhiteSpace(bootstrapPassword))
    {
        if (bootstrapUsername.Length > 50 || bootstrapPassword.Length < 12)
            throw new InvalidOperationException("BootstrapAdmin requires a username up to 50 characters and a password of at least 12 characters.");

        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var adminRole = await db.VaiTros.FirstOrDefaultAsync(role => role.TenVaiTro == "Admin");
        if (adminRole == null)
        {
            adminRole = new VaiTro { TenVaiTro = "Admin" };
            db.VaiTros.Add(adminRole);
            await db.SaveChangesAsync();
        }

        var existingAccount = await db.NguoiDungs.FirstOrDefaultAsync(user => user.TenDangNhap == bootstrapUsername);
        if (existingAccount == null)
        {
            var account = new NguoiDung
            {
                TenDangNhap = bootstrapUsername,
                HoTen = "Quản trị viên",
                TrangThai = true,
                MaVaiTro = adminRole.MaVaiTro
            };
            account.MatKhau = new PasswordHasher<NguoiDung>().HashPassword(account, bootstrapPassword);
            db.NguoiDungs.Add(account);
            await db.SaveChangesAsync();
            app.Logger.LogWarning("Created the initial administrator {Username}. Remove BootstrapAdmin settings from the host now.", bootstrapUsername);
        }
        else if (existingAccount.MaVaiTro != adminRole.MaVaiTro)
        {
            throw new InvalidOperationException("BootstrapAdmin username already belongs to a non-admin account. Choose a new username; no account was changed.");
        }
    }
}

if (app.Environment.IsDevelopment())
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await db.Database.MigrateAsync();
    var adminRole = await db.VaiTros.FirstOrDefaultAsync(role => role.TenVaiTro == "Admin");
    if (adminRole == null)
    {
        adminRole = new VaiTro { TenVaiTro = "Admin" };
        db.VaiTros.Add(adminRole);
        await db.SaveChangesAsync();
    }

    const string adminUsername = "admin";
    const string adminPassword = "Admin@123";
    var admin = await db.NguoiDungs.FirstOrDefaultAsync(user => user.TenDangNhap == adminUsername);
    var passwordHasher = new PasswordHasher<NguoiDung>();
    if (admin == null)
    {
        admin = new NguoiDung
        {
            TenDangNhap = adminUsername,
            HoTen = "Quản trị viên",
            TrangThai = true,
            MaVaiTro = adminRole.MaVaiTro
        };
        admin.MatKhau = passwordHasher.HashPassword(admin, adminPassword);
        db.NguoiDungs.Add(admin);
        await db.SaveChangesAsync();
    }
    else
    {
        admin.MaVaiTro = adminRole.MaVaiTro;
        admin.TrangThai = true;
        if (passwordHasher.VerifyHashedPassword(admin, admin.MatKhau, adminPassword) == PasswordVerificationResult.Failed)
            admin.MatKhau = passwordHasher.HashPassword(admin, adminPassword);
        await db.SaveChangesAsync();
    }
    var employeeRoles = await db.VaiTros
        .Where(role => role.TenVaiTro == "Nhân viên" || role.TenVaiTro == "Nhân viên thu ngân")
        .OrderBy(role => role.TenVaiTro == "Nhân viên" ? 0 : 1)
        .ToListAsync();
    var staffRole = employeeRoles.FirstOrDefault();
    if (staffRole == null)
    {
        staffRole = new VaiTro { TenVaiTro = "Nhân viên" };
        db.VaiTros.Add(staffRole);
        await db.SaveChangesAsync();
    }
    else if (staffRole.TenVaiTro != "Nhân viên")
    {
        staffRole.TenVaiTro = "Nhân viên";
        await db.SaveChangesAsync();
    }

    var duplicateStaffRoleIds = employeeRoles
        .Where(role => role.MaVaiTro != staffRole.MaVaiTro)
        .Select(role => role.MaVaiTro)
        .ToList();
    if (duplicateStaffRoleIds.Count > 0)
    {
        var accountsToMerge = await db.NguoiDungs
            .Where(account => duplicateStaffRoleIds.Contains(account.MaVaiTro))
            .ToListAsync();
        foreach (var account in accountsToMerge)
            account.MaVaiTro = staffRole.MaVaiTro;
        await db.SaveChangesAsync();

        var duplicateRoles = await db.VaiTros
            .Where(role => duplicateStaffRoleIds.Contains(role.MaVaiTro))
            .ToListAsync();
        db.VaiTros.RemoveRange(duplicateRoles);
        await db.SaveChangesAsync();
    }
    foreach (var people in new[] { 5, 7, 11 })
    {
        if (!await db.LoaiSans.AnyAsync(type => type.SoLuongToiDa == people))
            db.LoaiSans.Add(new LoaiSan { TenLoaiSan = $"Sân {people} người", SoLuongToiDa = people });
    }
    await db.SaveChangesAsync();

    var fieldTypes = await db.LoaiSans.OrderBy(type => type.SoLuongToiDa).ToListAsync();
    foreach (var type in fieldTypes)
    {
        if (!await db.SanBongs.AnyAsync(field => field.MaLoaiSan == type.MaLoaiSan))
        {
            var players = type.SoLuongToiDa;
            var image = players switch
            {
                5 => "https://images.unsplash.com/photo-1522778119026-d647f0596c20?auto=format&fit=crop&w=1200&q=80",
                7 => "https://images.unsplash.com/photo-1518604666860-9ed391f76460?auto=format&fit=crop&w=1200&q=80",
                _ => "https://images.unsplash.com/photo-1729843352938-0e10fbf96585?auto=format&fit=crop&w=1200&q=80"
            };
            db.SanBongs.Add(new SanBong
            {
                TenSan = $"Sân {players} người ({(players == 5 ? "A1" : players == 7 ? "B1" : "C1")})",
                MaLoaiSan = type.MaLoaiSan,
                MoTa = "Sân cỏ nhân tạo, có đèn chiếu sáng buổi tối.",
                DiaChi = "Quận 1, Thành phố Hồ Chí Minh",
                ViDo = players switch { 5 => 10.7765, 7 => 10.7774, _ => 10.7785 },
                KinhDo = players switch { 5 => 106.7005, 7 => 106.7014, _ => 106.7025 },
                HinhAnh = image,
                TrangThai = "Hoạt động"
            });
        }
    }
    await db.SaveChangesAsync();

    var fieldsWithOldElevenAsideImages = await db.SanBongs
        .Where(field => field.HinhAnh != null &&
            (field.HinhAnh.Contains("photo-1508098682722-e99c43a406b2") || field.HinhAnh.Contains("photo-1546717003-caee5f93a9db")))
        .ToListAsync();
    foreach (var field in fieldsWithOldElevenAsideImages)
        field.HinhAnh = "https://images.unsplash.com/photo-1729843352938-0e10fbf96585?auto=format&fit=crop&w=1200&q=80";
    if (fieldsWithOldElevenAsideImages.Count > 0)
        await db.SaveChangesAsync();

    var fieldsWithoutPrices = await db.SanBongs.Include(field => field.BangGias)
        .Where(field => !field.BangGias.Any()).ToListAsync();
    foreach (var field in fieldsWithoutPrices)
    {
        var players = await db.LoaiSans.Where(type => type.MaLoaiSan == field.MaLoaiSan).Select(type => type.SoLuongToiDa).FirstAsync();
        var morning = players switch { 5 => 160000m, 7 => 280000m, _ => 550000m };
        var afternoon = players switch { 5 => 220000m, 7 => 350000m, _ => 700000m };
        var evening = players switch { 5 => 300000m, 7 => 450000m, _ => 900000m };
        db.BangGias.AddRange(
            new BangGia { MaSan = field.MaSan, GioBatDau = TimeSpan.FromHours(6), GioKetThuc = TimeSpan.FromHours(15), GiaTien = morning, LoaiNgay = "Tất cả" },
            new BangGia { MaSan = field.MaSan, GioBatDau = TimeSpan.FromHours(15), GioKetThuc = TimeSpan.FromHours(18), GiaTien = afternoon, LoaiNgay = "Tất cả" },
            new BangGia { MaSan = field.MaSan, GioBatDau = TimeSpan.FromHours(18), GioKetThuc = TimeSpan.FromHours(23), GiaTien = evening, LoaiNgay = "Tất cả" });
    }
    if (!await db.LoaiThanhToans.AnyAsync())
        db.LoaiThanhToans.AddRange(new LoaiThanhToan { TenLoaiTT = "Tiền mặt" }, new LoaiThanhToan { TenLoaiTT = "Chuyển khoản" }, new LoaiThanhToan { TenLoaiTT = "Thẻ" });
    await db.SaveChangesAsync();
    await DevelopmentDataSeeder.SeedAsync(db);
}

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
    app.UseHttpsRedirection();
}

app.UseStaticFiles();

app.UseRouting();
app.UseStatusCodePagesWithReExecute("/Home/HttpError/{0}");
app.UseRateLimiter();

app.UseAuthentication();

app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();


