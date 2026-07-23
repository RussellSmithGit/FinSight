using FinSight.Data;
using FinSight.Web.Components;
using FinSight.Web.Endpoints;
using FinSight.Web.Services;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.FluentUI.AspNetCore.Components;
using QuestPDF.Infrastructure;

// QuestPDF Community licence (free for individuals and small businesses).
QuestPDF.Settings.License = LicenseType.Community;

var builder = WebApplication.CreateBuilder(args);

// Razor components + Fluent UI
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

builder.Services.AddFluentUIComponents();

// Cascading auth state for components
builder.Services.AddCascadingAuthenticationState();
builder.Services.AddHttpContextAccessor();

// Cookie authentication. Idle timeout is enforced via a sliding cookie plus a
// client-side warning component (see IdleTimeout.razor).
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

// WebAuthn / FIDO2 passkeys. Ceremony options are held in a server-side session
// between the begin/complete calls.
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

// FinSight data access (ADO.NET + stored procedures; no EF Core)
var connectionString = builder.Configuration.GetConnectionString("FinSight")
    ?? throw new InvalidOperationException("Connection string 'FinSight' was not found.");
builder.Services.AddFinSightData(connectionString);

// App services
builder.Services.AddScoped<CsvTransactionParser>();
builder.Services.AddScoped<PageAccessService>();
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
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}

app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();

app.UseAuthentication();
app.UseAuthorization();

app.UseSession();

app.UseAntiforgery();

app.MapStaticAssets();
app.MapAuthEndpoints();
app.MapPasskeyEndpoints();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
