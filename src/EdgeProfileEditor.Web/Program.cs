using EdgeProfileEditor.Core;
using EdgeProfileEditor.Web.Components;
using EdgeProfileEditor.Web.Services;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

builder.Services.AddSingleton<GarminDriveScanner>();
builder.Services.AddSingleton<CatalogService>();
builder.Services.AddSingleton(_ =>
{
    var repoRoot = Path.GetFullPath(Path.Combine(builder.Environment.ContentRootPath, "..", ".."));
    var backupsDir = Directory.Exists(Path.Combine(repoRoot, "src"))
        ? Path.Combine(repoRoot, "backups")
        : Path.Combine(builder.Environment.ContentRootPath, "backups");
    return new FitBackupService(backupsDir);
});

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
