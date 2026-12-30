using WaterFlow.Api;
using WaterFlow.Api.Audit;
using WaterFlow.Api.Auth;
using WaterFlow.Api.Data;
using WaterFlow.Api.Directory;
using WaterFlow.Api.Documents;
using WaterFlow.Api.Import;
using Microsoft.AspNetCore.HttpOverrides;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();
builder.Services.AddHealthChecks();
builder.Services.AddWaterFlowData(builder.Configuration);
builder.Services.AddWaterFlowAuth(builder.Configuration);
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedHost | ForwardedHeaders.XForwardedProto;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

var app = builder.Build();

var pathBase = app.Configuration["ASPNETCORE_PATHBASE"];
if (!string.IsNullOrWhiteSpace(pathBase))
{
    app.UsePathBase(pathBase);
}

app.UseForwardedHeaders();
app.UseMiddleware<HostTenantMiddleware>();
app.UseAuthentication();
app.UseMiddleware<JwtHostBindingMiddleware>();
app.UseAuthorization();

app.MapOpenApi();

app.MapGet("/", () => Results.Ok(WaterFlowEndpoints.GetStatus()));

app.MapGet("/hello", WaterFlowEndpoints.GetHello);

app.MapGet("/hello2", WaterFlowEndpoints.GetHello2);

app.MapHealthChecks("/health");

app.MapAuthEndpoints();
app.MapTenantHostEndpoints();
app.MapTenantEndpoints();
app.MapPlatformAdminEndpoints();
app.MapImportEndpoints();
app.MapAccountEndpoints();
app.MapServiceLocationEndpoints();
app.MapMeterEndpoints();
app.MapServiceChangeEndpoints();
app.MapReadingEndpoints();
app.MapDashboardEndpoints();
app.MapBillingEndpoints();
app.MapNetworkEndpoints();
app.MapDocumentEndpoints();
app.MapAuditEndpoints();

await DatabaseStartup.ApplyAsync(app);

app.Run();

public partial class Program { }
