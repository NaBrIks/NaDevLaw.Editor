using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using NaDevLaw.Editor.Services;
using NaWebUI.Core;

namespace NaDevLaw.Editor.Components.Pages;

public partial class DiffPage : IAsyncDisposable
{
    [Inject] private LawWorkspaceService Workspace { get; set; } = default!;
    [Inject] private NaNotificationLog Log { get; set; } = default!;
    [Inject] private IJSRuntime JS { get; set; } = default!;

    private IJSObjectReference? _coreModule;
    private string _diffText = string.Empty;
    private string[] _diffLines = [];
    private string? _checkerOutput;
    private int? _checkerExitCode;

    protected override async Task OnInitializedAsync()
    {
        await RefreshDiffAsync();
    }

    private async Task RefreshDiffAsync()
    {
        _diffText = await Workspace.GetGitDiffAsync();
        _diffLines = string.IsNullOrEmpty(_diffText)
            ? []
            : _diffText.Replace("\r\n", "\n").Split('\n');
    }

    private async Task RunCheckerAsync()
    {
        var (exitCode, output) = await Workspace.RunCheckerAsync();
        _checkerExitCode = exitCode;
        _checkerOutput = output;
        Log.Add(
            exitCode == 0 ? NaSeverity.Success : NaSeverity.Danger,
            exitCode == 0 ? "check-constitution.py: OK" : $"check-constitution.py: код {exitCode}");
    }

    private async Task CopyDiffAsync()
    {
        if (string.IsNullOrWhiteSpace(_diffText))
        {
            return;
        }

        try
        {
            _coreModule ??= await JS.InvokeAsync<IJSObjectReference>("import", "./_content/NaWebUI.Core/js/na-core.mjs");
            await _coreModule.InvokeAsync<bool>("copyTextToClipboard", _diffText);
            Log.Add(NaSeverity.Success, "git diff скопирован в буфер");
        }
        catch (Exception ex) when (ex is JSDisconnectedException or ObjectDisposedException or TaskCanceledException or OperationCanceledException)
        {
            NaJsInterop.HandleDisconnect(ex, null, nameof(CopyDiffAsync));
        }
    }

    private static string ClassifyDiffLine(string line)
    {
        if (line.StartsWith("+", StringComparison.Ordinal) && !line.StartsWith("+++", StringComparison.Ordinal))
        {
            return "law-diff-add";
        }

        if (line.StartsWith("-", StringComparison.Ordinal) && !line.StartsWith("---", StringComparison.Ordinal))
        {
            return "law-diff-del";
        }

        if (line.StartsWith("@@", StringComparison.Ordinal))
        {
            return "law-diff-hunk";
        }

        return string.Empty;
    }

    public async ValueTask DisposeAsync()
    {
        await NaJsInterop.DisposeSafeAsync(_coreModule);
    }
}
