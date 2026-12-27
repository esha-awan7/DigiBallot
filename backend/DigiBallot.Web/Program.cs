// DigiBallot.Web - application entry point.
// Composition root: every service is registered here (dependency injection), then the HTTP pipeline is built.

using DigiBallot.Web.Data;
using DigiBallot.Web.Domain.Entities;
using DigiBallot.Web.Services;
using DigiBallot.Web.Services.Abstractions;
using DigiBallot.Web.Services.Infrastructure;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

/* The static frontend files (CSS, JavaScript, libraries) live in the repository's frontend/wwwroot folder. */
var builder = WebApplication.CreateBuilder(new WebApplicationOptions
{
    Args = args,
    WebRootPath = FindFrontendWebRoot()
});

/* ------------------------------------------------------------------ Configuration check */

var connectionString = builder.Configuration.GetConnectionString("DigiBallot");
if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException(
        "The connection string 'ConnectionStrings:DigiBallot' is empty. Set it with dotnet user-secrets " +
        "(see README.md, step 'Set the secrets'). Example for a local SQL Server: " +
        "Server=localhost;Database=DigiBallot;User Id=digiballot_app;Password=...;TrustServerCertificate=True");
}

/* ------------------------------------------------------------------ Options (bound from appsettings + user-secrets) */

builder.Services.Configure<SmtpOptions>(builder.Configuration.GetSection(SmtpOptions.SectionName));
builder.Services.Configure<OtpOptions>(builder.Configuration.GetSection(OtpOptions.SectionName));
builder.Services.Configure<SeedOptions>(builder.Configuration.GetSection(SeedOptions.SectionName));

/* ------------------------------------------------------------------ Infrastructure */

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, CurrentUser>();
builder.Services.AddSingleton<IPasswordHasher<User>, PasswordHasher<User>>();

/* Polymorphism (decision D13): console email in Development when SMTP is not configured, MailKit SMTP otherwise. */
var smtpHost = builder.Configuration[$"{SmtpOptions.SectionName}:Host"];
if (builder.Environment.IsDevelopment() && string.IsNullOrWhiteSpace(smtpHost))
{
    builder.Services.AddScoped<IEmailSender, ConsoleEmailSender>();
}
else
{
    builder.Services.AddScoped<IEmailSender, SmtpEmailSender>();
}

/* ------------------------------------------------------------------ Data access (database-first, no migrations) */

builder.Services.AddScoped<SessionContextInterceptor>();
builder.Services.AddDbContext<DigiBallotDbContext>((serviceProvider, options) =>
{
    options.UseSqlServer(connectionString);
    options.AddInterceptors(serviceProvider.GetRequiredService<SessionContextInterceptor>());
});
builder.Services.AddScoped<AdminSeeder>();

/* ------------------------------------------------------------------ Module services (one interface per module) */

builder.Services.AddScoped<IOtpService, OtpService>();
builder.Services.AddScoped<IAccountService, AccountService>();
builder.Services.AddScoped<ILocationService, LocationService>();
builder.Services.AddScoped<IApprovalSettingsService, ApprovalSettingsService>();
builder.Services.AddScoped<IVoterService, VoterService>();
builder.Services.AddScoped<IPartyService, PartyService>();
builder.Services.AddScoped<ICandidateService, CandidateService>();
builder.Services.AddScoped<IElectionService, ElectionService>();
builder.Services.AddScoped<IVotingService, VotingService>();
builder.Services.AddScoped<IResultsService, ResultsService>();
builder.Services.AddScoped<IDashboardService, DashboardService>();
builder.Services.AddScoped<IAuditLogService, AuditLogService>();
builder.Services.AddHostedService<ApprovalWorker>();

/* ------------------------------------------------------------------ Authentication and authorisation */

builder.Services
    .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login";
        options.LogoutPath = "/Account/Logout";
        options.AccessDeniedPath = "/Account/AccessDenied";
        options.Cookie.Name = "DigiBallot.Auth";
        options.Cookie.HttpOnly = true;
        options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.ExpireTimeSpan = TimeSpan.FromHours(2);
        options.SlidingExpiration = true;
    });
builder.Services.AddAuthorization();

/* MVC with a global anti-forgery (CSRF) check on every POST. */
builder.Services.AddControllersWithViews(options =>
{
    options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
});

var app = builder.Build();

/* ------------------------------------------------------------------ Startup checks and admin seeding */

if (string.IsNullOrWhiteSpace(app.Configuration[$"{OtpOptions.SectionName}:HmacKey"]))
{
    app.Logger.LogWarning("Otp:HmacKey is empty: registration emails cannot be sent until it is set with dotnet user-secrets.");
}

if (app.Environment.IsDevelopment() && string.IsNullOrWhiteSpace(smtpHost))
{
    app.Logger.LogWarning("Smtp:Host is empty: OTP codes will be printed in this console instead of being emailed (Development only).");
}

using (var scope = app.Services.CreateScope())
{
    try
    {
        await scope.ServiceProvider.GetRequiredService<AdminSeeder>().SeedAsync();
    }
    catch (Exception ex)
    {
        app.Logger.LogCritical(ex,
            "Could not reach the DigiBallot database. Check that SQL Server is running, that database/DigiBallot.sql " +
            "and database/DigiBallot_AppLogin.sql were executed, and that the connection string in user-secrets is correct.");
    }
}

/* ------------------------------------------------------------------ HTTP pipeline */

if (app.Environment.IsDevelopment())
{
    app.UseDeveloperExceptionPage();
}
else
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseStatusCodePagesWithReExecute("/Home/Error", "?code={0}");
app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();

app.MapAreaControllerRoute(
    name: "admin",
    areaName: "Admin",
    pattern: "Admin/{controller=Dashboard}/{action=Index}/{id?}");

app.MapAreaControllerRoute(
    name: "voter",
    areaName: "Voter",
    pattern: "Voter/{controller=Profile}/{action=Index}/{id?}");

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();

/* Looks upward from the working folder (and from the build output folder) for frontend/wwwroot,
   so the app starts the same way from Visual Studio, from "dotnet run" and from run.ps1. */
static string FindFrontendWebRoot()
{
    foreach (var start in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
    {
        for (var dir = new DirectoryInfo(start); dir is not null; dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, "frontend", "wwwroot");
            if (Directory.Exists(candidate))
            {
                return candidate;
            }
        }
    }

    throw new InvalidOperationException(
        "Could not find the frontend/wwwroot folder. Keep the 'frontend' and 'backend' folders side by side, as in the repository.");
}
