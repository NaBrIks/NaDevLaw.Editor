using System.Diagnostics;
using NaDevLaw.Editor.Components;
using NaDevLaw.Editor.Models;
using NaDevLaw.Editor.Services;
using NaWebUI.Core;
using NaWebUI.Shell;

var builder = WebApplication.CreateBuilder(args);

var (repoPath, repoSource) = ResolveRepositoryPath(builder.Configuration);
if (!Directory.Exists(repoPath))
{
    throw new DirectoryNotFoundException(
        $"NaDevLaw repository directory not found: {repoPath}. Set NADEVLAW_REPO or pass --repo <path>.");
}

builder.Services.AddSingleton(new LawEditorOptions
{
    RepositoryPath = repoPath,
    RepositoryPathSource = repoSource
});

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

var appearanceOptions = new NaAppearanceOptions
{
    StoragePrefix = "na.devlaw.editor",
    DefaultTheme = "cream",
    DefaultDensity = NaDensity.Nano,
    DefaultPanelScheme = NaPanelScheme.Compact,
    DefaultLanguage = "ru",
    DefaultTooltips = true
};
builder.Services.AddSingleton(appearanceOptions);
builder.Services.AddScoped<NaUiText>(_ => new NaUiText(appearanceOptions.DefaultLanguage));
builder.Services.AddScoped<NaAppearanceState>();
builder.Services.AddScoped<NaConfirmService>();
builder.Services.AddScoped<NaNotificationLog>();
builder.Services.AddScoped<NaHelpRegistry>();
builder.Services.AddScoped<NaCommandRegistry>();

builder.Services.AddNaWebUIShell(options =>
{
    options.AppName = "NaDevLaw Editor";
    options.Version = "v0.1.0";
    options.Environment = "LOCAL";
    options.Navigation = [];
});

builder.Services.AddScoped<LawWorkspaceService>();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
}

app.UseAntiforgery();
app.MapStaticAssets();

app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Lifetime.ApplicationStarted.Register(() =>
{
    app.Logger.LogInformation("NaDevLaw data repository ({Source}): {Path}", repoSource, repoPath);

    if (!ShouldOpenBrowser(builder.Configuration))
    {
        return;
    }

    var url = app.Urls.FirstOrDefault() ?? "http://127.0.0.1:5185";
    try
    {
        Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
    }
    catch (Exception ex)
    {
        app.Logger.LogWarning(ex, "Could not auto-open browser at {Url}", url);
    }
});

app.Run();

static (string Path, string Source) ResolveRepositoryPath(IConfiguration config)
{
    var cliRepo = config["repo"];
    if (!string.IsNullOrWhiteSpace(cliRepo))
    {
        return (System.IO.Path.GetFullPath(cliRepo), "--repo");
    }

    var envRepo = Environment.GetEnvironmentVariable("NADEVLAW_REPO");
    if (!string.IsNullOrWhiteSpace(envRepo))
    {
        return (System.IO.Path.GetFullPath(envRepo), "env:NADEVLAW_REPO");
    }

    var configured = config["LawEditor:RepositoryPath"];
    if (!string.IsNullOrWhiteSpace(configured))
    {
        return (System.IO.Path.GetFullPath(configured), "config:LawEditor:RepositoryPath");
    }

    var discovered = TryFindSiblingRepository(Directory.GetCurrentDirectory())
                     ?? TryFindSiblingRepository(AppContext.BaseDirectory);
    if (discovered is not null)
    {
        return (discovered, "auto-sibling");
    }

    throw new DirectoryNotFoundException(
        "NaDevLaw repository not found automatically. Set env var NADEVLAW_REPO or pass --repo <path>.");
}

static string? TryFindSiblingRepository(string startDir)
{
    var dir = new DirectoryInfo(startDir);
    for (var depth = 0; depth < 6 && dir is not null; depth++, dir = dir.Parent)
    {
        var candidate = System.IO.Path.Combine(dir.FullName, "NaDevLaw");
        if (File.Exists(System.IO.Path.Combine(candidate, "00_CORE_INVARIANTS.md")))
        {
            return System.IO.Path.GetFullPath(candidate);
        }
    }

    return null;
}

static bool ShouldOpenBrowser(IConfiguration config)
{
    var envFlag = Environment.GetEnvironmentVariable("NADEVLAW_OPEN_BROWSER");
    if (!string.IsNullOrWhiteSpace(envFlag))
    {
        return envFlag == "1" || string.Equals(envFlag, "true", StringComparison.OrdinalIgnoreCase);
    }

    return string.Equals(config["LawEditor:OpenBrowser"], "true", StringComparison.OrdinalIgnoreCase)
           || string.Equals(config["open"], "true", StringComparison.OrdinalIgnoreCase);
}
