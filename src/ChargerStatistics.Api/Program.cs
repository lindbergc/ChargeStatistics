using ChargerStatistics.Api.Data;
using ChargerStatistics.Api.Services;
using ChargerStatistics.Api.Services.Zaptec;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddOpenApi();

var connectionString = builder.Configuration.GetConnectionString("Default")
    ?? "Data Source=chargerstatistics.db";

builder.Services.AddDbContext<AppDbContext>(options => options.UseSqlite(connectionString));
builder.Services.AddScoped<SyncService>();
builder.Services.AddScoped<ReportingService>();
builder.Services.AddScoped<InitialDataSeeder>();
var zaptecSection = builder.Configuration.GetSection("Zaptec");
builder.Services.Configure<ZaptecApiOptions>(zaptecSection);

var zaptecStartupOptions = zaptecSection.Get<ZaptecApiOptions>() ?? new ZaptecApiOptions();
if (zaptecStartupOptions.UseMock)
{
    builder.Services.AddSingleton<IZaptecClient, MockZaptecClient>();
}
else
{
    builder.Services.AddHttpClient("Zaptec");
    builder.Services.AddSingleton<IZaptecClient, RealZaptecClient>();
}
builder.Services.AddHostedService<ScheduledSyncHostedService>();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var logger = scope.ServiceProvider
        .GetRequiredService<ILoggerFactory>()
        .CreateLogger("Startup");
    var zaptecOptions = scope.ServiceProvider
        .GetRequiredService<IOptions<ZaptecApiOptions>>()
        .Value;

    var mode = zaptecOptions.UseMock ? "Mock" : "Real Zaptec";
    var authMode = zaptecOptions.UseClientCredentials ? "ClientCredentials" : "Password";

    if (logger.IsEnabled(LogLevel.Information))
    {
        logger.LogInformation(
            "Zaptec mode: {Mode}. Auth: {AuthMode}. InstallationId: {InstallationId}. BaseUrl: {BaseUrl}",
            mode,
            authMode,
            string.IsNullOrWhiteSpace(zaptecOptions.InstallationId) ? "(empty)" : zaptecOptions.InstallationId,
            zaptecOptions.BaseUrl);
    }
}

using (var scope = app.Services.CreateScope())
{
    var seeder = scope.ServiceProvider.GetRequiredService<InitialDataSeeder>();
    await seeder.SeedAsync(CancellationToken.None);
}

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

app.UseAuthorization();

app.MapGet("/health", () => Results.Ok(new { status = "ok" }));

app.MapControllers();

app.Run();
