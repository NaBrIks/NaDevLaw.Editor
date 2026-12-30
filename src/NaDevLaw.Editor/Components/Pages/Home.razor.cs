using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using NaDevLaw.Editor.Models;
using NaDevLaw.Editor.Services;
using NaWebUI.Core;

namespace NaDevLaw.Editor.Components.Pages;

public partial class Home : IAsyncDisposable
{
    [Inject] private LawWorkspaceService Workspace { get; set; } = default!;
    [Inject] private NaConfirmService ConfirmService { get; set; } = default!;
    [Inject] private NaNotificationLog Log { get; set; } = default!;
    [Inject] private IJSRuntime JS { get; set; } = default!;

    private readonly HashSet<string> _collapsedDomains = new(StringComparer.Ordinal);
    private readonly HashSet<string> _collapsedFiles = new(StringComparer.Ordinal);

    private ElementReference _workbenchRef;
    private ElementReference _splitterRef;
    private IJSObjectReference? _splitterModule;
    private IJSObjectReference? _splitterHandle;

    private string _searchQuery = string.Empty;
    private string _docViewMode = "split";
    private LawDocFile? _selectedDoc;
    private LawFile? _selectedFile;
    private LawRule? _selectedRule;
    private LawFile? _dragFile;
    private LawRule? _dragRule;
    private string? _dropTargetKey;

    protected override void OnInitialized()
    {
        CollapseAll();
        SelectFirstRule();
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!firstRender)
        {
            return;
        }

        try
        {
            _splitterModule = await JS.InvokeAsync<IJSObjectReference>("import", "./js/editor-splitter.mjs");
            _splitterHandle = await _splitterModule.InvokeAsync<IJSObjectReference>(
                "initSplitter",
                _workbenchRef,
                _splitterRef,
                "na.devlaw.editor.treeWidth");
        }
        catch (Exception ex) when (ex is JSDisconnectedException or ObjectDisposedException or TaskCanceledException or OperationCanceledException)
        {
            NaJsInterop.HandleDisconnect(ex, null, nameof(Home));
        }
    }

    private void SelectFirstRule()
    {
        foreach (var domain in Workspace.Snapshot.Domains)
        {
            foreach (var file in domain.Files)
            {
                if (file.Rules.Count > 0)
                {
                    _selectedDoc = null;
                    _selectedFile = file;
                    _selectedRule = file.Rules[0];
                    return;
                }
            }
        }

        _selectedFile = null;
        _selectedRule = null;
    }

    private bool IsDomainExpanded(string folder) =>
        !string.IsNullOrWhiteSpace(_searchQuery) || !_collapsedDomains.Contains(folder);

    private bool IsFileExpanded(string path) =>
        !string.IsNullOrWhiteSpace(_searchQuery) || !_collapsedFiles.Contains(path);

    private void ExpandAll()
    {
        _collapsedDomains.Clear();
        _collapsedFiles.Clear();
    }

    private void CollapseAll()
    {
        _collapsedDomains.Clear();
        _collapsedFiles.Clear();
        foreach (var domain in Workspace.Snapshot.Domains)
        {
            _collapsedDomains.Add(domain.FolderName);
            foreach (var file in domain.Files)
            {
                _collapsedFiles.Add(file.RelativePath);
            }
        }
    }

    private void ToggleDomain(string folder)
    {
        if (!_collapsedDomains.Add(folder))
        {
            _collapsedDomains.Remove(folder);
        }
    }

    private void ToggleFile(string path)
    {
        if (!_collapsedFiles.Add(path))
        {
            _collapsedFiles.Remove(path);
        }
    }

    private bool MatchesDocQuery(LawDocFile doc)
    {
        if (string.IsNullOrWhiteSpace(_searchQuery))
        {
            return true;
        }

        var q = _searchQuery.Trim();
        return doc.RelativePath.Contains(q, StringComparison.OrdinalIgnoreCase)
               || doc.DisplayTitle.Contains(q, StringComparison.OrdinalIgnoreCase)
               || doc.Content.Contains(q, StringComparison.OrdinalIgnoreCase);
    }

    private IEnumerable<LawRule> FilterRules(LawFile file)
    {
        if (string.IsNullOrWhiteSpace(_searchQuery))
        {
            return file.Rules;
        }

        var q = _searchQuery.Trim();
        return file.Rules.Where(r =>
            r.Id.Contains(q, StringComparison.OrdinalIgnoreCase)
            || r.Title.Contains(q, StringComparison.OrdinalIgnoreCase)
            || r.Body.Contains(q, StringComparison.OrdinalIgnoreCase)
            || r.BadExample.Contains(q, StringComparison.OrdinalIgnoreCase)
            || r.GoodExample.Contains(q, StringComparison.OrdinalIgnoreCase));
    }

    private void SelectDoc(LawDocFile doc)
    {
        _selectedDoc = doc;
        _selectedFile = null;
        _selectedRule = null;
    }

    private void UpdateDocContent(string content)
    {
        if (_selectedDoc is null)
        {
            return;
        }

        _selectedDoc.Content = content;
        Workspace.MarkDocDirty(_selectedDoc);
    }

    private void SelectRule(LawFile file, LawRule rule)
    {
        _selectedDoc = null;
        _selectedFile = file;
        _selectedRule = rule;
    }

    private void UpdateRuleField(Action<LawRule> apply)
    {
        if (_selectedRule is null || _selectedFile is null)
        {
            return;
        }

        apply(_selectedRule);
        Workspace.MarkDirty(_selectedFile);
    }

    private void StartDrag(LawFile file, LawRule rule)
    {
        _dragFile = file;
        _dragRule = rule;
    }

    private void ClearDrag()
    {
        _dragFile = null;
        _dragRule = null;
        _dropTargetKey = null;
    }

    private void DropOnRule(LawFile targetFile, LawRule targetRule)
    {
        if (_dragFile is null || _dragRule is null)
        {
            return;
        }

        if (_dragRule.InternalKey == targetRule.InternalKey)
        {
            ClearDrag();
            return;
        }

        var oldId = _dragRule.Id;
        var targetIndex = targetFile.Rules.FindIndex(r => r.InternalKey == targetRule.InternalKey);
        if (targetIndex < 0)
        {
            targetIndex = targetFile.Rules.Count;
        }

        Workspace.MoveRule(_dragFile, _dragRule.InternalKey, targetFile, targetIndex);
        _selectedDoc = null;
        _selectedFile = targetFile;
        _selectedRule = _dragRule;
        Log.Add(NaSeverity.Info, $"Перемещено: {oldId} -> {_selectedRule.Id}");
        ClearDrag();
    }

    private void DropOnFile(LawFile targetFile)
    {
        if (_dragFile is null || _dragRule is null)
        {
            return;
        }

        var oldId = _dragRule.Id;
        Workspace.MoveRule(_dragFile, _dragRule.InternalKey, targetFile, targetFile.Rules.Count);
        _selectedDoc = null;
        _selectedFile = targetFile;
        _selectedRule = _dragRule;
        Log.Add(NaSeverity.Info, $"Перенесено в {Path.GetFileName(targetFile.RelativePath)}: {oldId} -> {_selectedRule.Id}");
        ClearDrag();
    }

    private bool CanMoveUp() =>
        _selectedFile is not null && _selectedRule is not null && _selectedFile.Rules.FindIndex(r => r.InternalKey == _selectedRule.InternalKey) > 0;

    private bool CanMoveDown()
    {
        if (_selectedFile is null || _selectedRule is null)
        {
            return false;
        }

        var idx = _selectedFile.Rules.FindIndex(r => r.InternalKey == _selectedRule.InternalKey);
        return idx >= 0 && idx < _selectedFile.Rules.Count - 1;
    }

    private void MoveSelectedUp()
    {
        if (_selectedFile is null || _selectedRule is null || !CanMoveUp())
        {
            return;
        }

        var idx = _selectedFile.Rules.FindIndex(r => r.InternalKey == _selectedRule.InternalKey);
        Workspace.MoveRule(_selectedFile, _selectedRule.InternalKey, _selectedFile, idx - 1);
    }

    private void MoveSelectedDown()
    {
        if (_selectedFile is null || _selectedRule is null || !CanMoveDown())
        {
            return;
        }

        var idx = _selectedFile.Rules.FindIndex(r => r.InternalKey == _selectedRule.InternalKey);
        Workspace.MoveRule(_selectedFile, _selectedRule.InternalKey, _selectedFile, idx + 2);
    }

    private void AddRuleToFile(LawFile file)
    {
        _collapsedDomains.Remove(file.DomainKey);
        _collapsedFiles.Remove(file.RelativePath);
        var added = Workspace.AddRule(file);
        _selectedDoc = null;
        _selectedFile = file;
        _selectedRule = added;
        Log.Add(NaSeverity.Success, $"Добавлено {added.Id}");
    }

    private async Task DeleteSelectedAsync()
    {
        if (_selectedFile is null || _selectedRule is null)
        {
            return;
        }

        var confirmed = await ConfirmService.ConfirmAsync(new NaConfirmRequest(
            $"Удалить правило {_selectedRule.Id}?",
            "Остальные правила в файле будут автоматически перенумерованы.",
            "Удалить",
            "Отмена",
            IsDestructive: true,
            Items: [new(_selectedRule.Id, _selectedRule.Title)]));

        if (!confirmed)
        {
            return;
        }

        var removedId = _selectedRule.Id;
        var file = _selectedFile;
        Workspace.DeleteRule(file, _selectedRule.InternalKey);
        _selectedRule = file.Rules.FirstOrDefault();
        if (_selectedRule is null)
        {
            SelectFirstRule();
        }

        Log.Add(NaSeverity.Warning, $"Удалено {removedId} (не сохранено до записи на диск)");
    }

    private async Task SaveAllAsync()
    {
        var count = await Workspace.SaveAllAsync();
        Log.Add(
            Workspace.Snapshot.Issues.Count == 0 ? NaSeverity.Success : NaSeverity.Warning,
            $"Сохранено файлов: {count}",
            $"Нарушений валидации: {Workspace.Snapshot.Issues.Count}");
    }

    private async Task RenumberAllAsync()
    {
        var confirmed = await ConfirmService.ConfirmAsync(new NaConfirmRequest(
            "Перенумеровать все правила 01..N?",
            "Будут устранены пропуски в нумерации и в два прохода обновлены ссылки во всех .md и tools/*.py.",
            "Перенумеровать",
            "Отмена",
            IsDestructive: false));
        if (!confirmed)
        {
            return;
        }

        var result = Workspace.RenumberAll();
        Log.Add(
            result.RulesRenamed > 0 ? NaSeverity.Info : NaSeverity.Success,
            result.RulesRenamed > 0
                ? $"Перенумеровано правил: {result.RulesRenamed} (обновлено .md: {result.MdFilesUpdated}, .py: {result.PyFilesUpdated})"
                : "Нумерация уже сквозная, изменений нет");
    }

    private async Task ReloadWithConfirmAsync()
    {
        if (Workspace.HasDirtyFiles)
        {
            var confirmed = await ConfirmService.ConfirmAsync(new NaConfirmRequest(
                "Сбросить несохранённые правки?",
                "Все несохранённые изменения будут потеряны и заменены содержимым с диска.",
                "Перезагрузить",
                "Отмена",
                IsDestructive: true));
            if (!confirmed)
            {
                return;
            }
        }

        Workspace.Reload();
        CollapseAll();
        SelectFirstRule();
        Log.Add(NaSeverity.Info, "Файлы перечитаны с диска");
    }

    private void ValidateNow()
    {
        Workspace.ValidateAll();
        Log.Add(
            Workspace.Snapshot.Issues.Count == 0 ? NaSeverity.Success : NaSeverity.Danger,
            Workspace.Snapshot.Issues.Count == 0
                ? "Проверка пройдена: 0 нарушений"
                : $"Найдено нарушений: {Workspace.Snapshot.Issues.Count}");
    }

    private static string BuildReferenceTooltip(LawRule rule)
    {
        var parts = new List<string>();
        if (rule.IsGuardedInChecker)
        {
            parts.Add("Проверка в tools/check-project.py");
        }

        if (rule.ReferencedInFiles.Count > 0)
        {
            parts.Add("Ссылки: " + string.Join(", ", rule.ReferencedInFiles));
        }

        return string.Join(" | ", parts);
    }

    public async ValueTask DisposeAsync()
    {
        await NaJsInterop.DisposeSafeAsync(_splitterHandle);
        await NaJsInterop.DisposeSafeAsync(_splitterModule);
    }
}
