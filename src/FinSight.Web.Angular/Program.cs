using FinSight.Data;
using FinSight.Web.Endpoints;
using FinSight.Web.Services;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.Extensions.FileProviders;
using QuestPDF.Infrastructure;

QuestPDF.Settings.License = LicenseType.Community;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddAntiforgery();
builder.Services.AddHttpContextAccessor();

var idleTimeoutMinutes = builder.Configuration.GetValue("IdleTimeout:TimeoutMinutes", 30);

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/login";
        options.LogoutPath = "/auth/logout";
        options.AccessDeniedPath = "/login";
        options.ExpireTimeSpan = TimeSpan.FromMinutes(idleTimeoutMinutes);
        options.SlidingExpiration = true;
        options.Cookie.Name = "FinSight.Auth";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
    });

builder.Services.AddAuthorization();

var fido2Config = builder.Configuration.GetSection("Fido2");
builder.Services.AddFido2(options =>
{
    options.ServerDomain = fido2Config.GetValue("ServerDomain", "localhost");
    options.ServerName = fido2Config.GetValue("ServerName", "FinSight");
    var origins = fido2Config.GetSection("Origins").Get<string[]>();
    if (origins is { Length: > 0 })
    {
        options.Origins = new HashSet<string>(origins, StringComparer.OrdinalIgnoreCase);
    }
    options.TimestampDriftTolerance = fido2Config.GetValue("TimestampDriftTolerance", 300000);
});

builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(options =>
{
    options.Cookie.Name = "FinSight.Passkey";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.Cookie.IsEssential = true;
    options.IdleTimeout = TimeSpan.FromMinutes(5);
});

var connectionString = builder.Configuration.GetConnectionString("FinSight")
    ?? throw new InvalidOperationException("Connection string 'FinSight' was not found.");
builder.Services.AddFinSightData(connectionString);

builder.Services.AddScoped<CsvTransactionParser>();
builder.Services.AddScoped<AnnualEstimatePdfService>();
builder.Services.AddScoped<CategorySummaryPdfService>();
builder.Services.AddScoped<AssetDivisionPdfService>();
builder.Services.AddScoped<AssetDivisionWhatIfPdfService>();
builder.Services.AddScoped<AssetGrowthPdfService>();
builder.Services.AddScoped<MicrosoftStockPricesPdfService>();
builder.Services.AddScoped<SpousalSupportPdfService>();
builder.Services.AddScoped<WhatIf401kPdfService>();
builder.Services.AddSingleton(new IdleTimeoutOptions(
    builder.Configuration.GetValue("IdleTimeout:TimeoutMinutes", 30),
    builder.Configuration.GetValue("IdleTimeout:WarningMinutes", 5)));

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}

app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();
app.UseStaticFiles();

var (angularDistRoot, angularIndexPath) = ResolveAngularDistFiles(app.Environment);
if (!string.IsNullOrWhiteSpace(angularDistRoot))
{
    var fileProvider = new PhysicalFileProvider(angularDistRoot);
    app.UseDefaultFiles(new DefaultFilesOptions { FileProvider = fileProvider });
    app.UseStaticFiles(new StaticFileOptions { FileProvider = fileProvider });
}

app.UseAuthentication();
app.UseAuthorization();

app.UseSession();

app.UseAntiforgery();

app.MapAuthEndpoints();
app.MapPasskeyEndpoints();
app.MapControllers();

if (!string.IsNullOrWhiteSpace(angularIndexPath))
{
    app.MapFallback(() => Results.File(angularIndexPath, "text/html"));
}
else if (app.Environment.IsDevelopment())
{
    app.MapGet("/", () => Results.Text("Angular client not built. Run npm install and npm run build in src\\FinSight.Web.Angular\\ClientApp."));
}

app.Run();

static (string? distRoot, string? indexPath) ResolveAngularDistFiles(IHostEnvironment env)
{
    var distContainer = Path.Combine(env.ContentRootPath, "ClientApp", "dist");
    if (!Directory.Exists(distContainer))
    {
        return (null, null);
    }

    var indexPath = Directory
        .GetFiles(distContainer, "index.html", SearchOption.AllDirectories)
        .FirstOrDefault();

    if (string.IsNullOrWhiteSpace(indexPath))
    {
        return (null, null);
    }

    return (Path.GetDirectoryName(indexPath), indexPath);
}
