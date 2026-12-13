using ApexPost.Application;
using ApexPost.Infrastructure;
using ApexPost.Infrastructure.Persistence;
using ApexPost.Observability;
using ApexPost.Web;

var builder = WebApplication.CreateBuilder(args);

// Structured logging (Serilog, sensitive-data masking) and OpenTelemetry tracing/metrics. Configuration: "Serilog" and "Telemetry" sections.
builder.AddApexPostObservability("ApexPost.Web", includeSql: true);

builder.Services.AddControllersWithViews();
builder.Services.AddApplication();
builder.Services.AddSqlInfrastructure(builder.Configuration);
builder.Services.AddCounterSaleConfiguration(builder.Configuration);
builder.Services.AddWebSecurity(builder.Configuration);

var app = builder.Build();

app.UseMiddleware<ApexPost.Web.Middleware.CorrelationIdMiddleware>();
// The Web app keeps its own correlation-id middleware (used by the audit filter and error pages); only the request log line is added here.
app.UseApexPostRequestLogging(addCorrelationMiddleware: false);
app.UseMiddleware<ApexPost.Web.Middleware.RequestTimingMiddleware>();
app.UseMiddleware<ApexPost.Web.Middleware.SafeExceptionMiddleware>();
app.UseMiddleware<ApexPost.Web.Middleware.SecurityHeadersMiddleware>();

if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();
app.UseCors();
app.UseRateLimiter();
app.UseMiddleware<ApexPost.Web.Middleware.MaintenanceModeMiddleware>();
app.UseMiddleware<ApexPost.Web.Middleware.EndpointProtectionMiddleware>();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.MapHealthChecks("/health").AllowAnonymous();

await app.RunAsync();

public partial class Program { }
