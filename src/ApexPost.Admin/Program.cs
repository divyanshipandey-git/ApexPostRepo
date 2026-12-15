using ApexPost.Admin.Auth;
using ApexPost.Admin.Components;
using ApexPost.Admin.Services;
using ApexPost.Client;
using ApexPost.Observability;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

var builder = WebApplication.CreateBuilder(args);

// Do not announce the web server product and version in a Server header (reduces fingerprinting).
builder.WebHost.ConfigureKestrel(kestrel => kestrel.AddServerHeader = false);

builder.AddApexPostObservability("ApexPost.Admin");

var apiBase = new Uri(builder.Configuration["Api:BaseUrl"] ?? throw new InvalidOperationException("Api:BaseUrl is not configured."));

// Static server-side rendering: no SignalR circuit, so HttpContext (and the session cookie holding the API JWT) is
// always available. Forms post back to the server; enhanced navigation makes it feel like an SPA.
builder.Services.AddRazorComponents();
builder.Services.AddCascadingAuthenticationState();
builder.Services.AddHttpContextAccessor();
builder.Services.AddSingleton(TimeProvider.System);

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.Cookie.Name = "apexpost.admin";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Strict;
        options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
        options.LoginPath = "/login";
        options.ReturnUrlParameter = "returnUrl";
        options.AccessDeniedPath = "/login?reason=denied";
        options.SlidingExpiration = false; // the session never outlives the API token
        options.Events.OnValidatePrincipal = async context =>
        {
            var token = context.Properties.GetTokenValue("access_token");
            var info = JwtInfo.TryRead(token);
            if (info is null || info.IsExpired(context.HttpContext.RequestServices.GetRequiredService<TimeProvider>()))
            {
                context.RejectPrincipal();
                await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            }
        };
    });
builder.Services.AddAuthorization(o => o.AddPolicy("Admin", p => p.RequireRole(AuthEndpoints.AdminRole)));
builder.Services.AddAntiforgery();

// Anonymous client used only for the token request on the login form.
builder.Services.AddHttpClient("api-auth", c => c.BaseAddress = apiBase);

// Week 4 typed client; the handler attaches the signed-in admin's JWT.
builder.Services.AddTransient<ApiTokenHandler>();
builder.Services.AddApexPostClient(apiBase).AddHttpMessageHandler<ApiTokenHandler>();
builder.Services.AddScoped<AdminApi>();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseApexPostRequestLogging();
app.Use(async (ctx, next) =>
{
    ctx.Response.Headers["X-Content-Type-Options"] = "nosniff";
    ctx.Response.Headers["X-Frame-Options"] = "DENY";
    ctx.Response.Headers["Content-Security-Policy"] = "default-src 'self'; img-src 'self' data:; object-src 'none'; base-uri 'self'; form-action 'self'; frame-ancestors 'none'";
    ctx.Response.Headers["Referrer-Policy"] = "no-referrer";
    await next();
});
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseStaticFiles();
app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();

app.MapAuthEndpoints();
app.MapRazorComponents<App>();

await app.RunAsync();

/// <summary>Marker for typed loggers and tests.</summary>
public partial class Program;
