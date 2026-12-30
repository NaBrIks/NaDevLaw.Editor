# NaDevLaw.Editor

> **Language:** English | [Русский](README.ru.md)

Lightweight local flat-file editor for the [NaDevLaw](https://github.com/NaBrIks/NaDevLaw) engineering constitution — edits live `.md` rule files **without a database** (`.NET 11` Blazor Interactive Server + [`NaWebUI`](https://github.com/NaBrIks/NaWebUI)).

![NaDevLaw.Editor — flat-file editor for the NaDevLaw engineering constitution](docs/images/nadevlaw-editor-cover.jpg)

## Features (v0.1.0)

- **Top-bar navigation** (no empty left sidebar): Rules Editor, Git Diff & Check, Settings.
- **Collapsible tree** (`Domain` → `File` → `Rule`, collapsed by default) with **Expand All / Collapse All**, live search (auto-expands matching branches), line-count budget indicator (`NN/150`), and a **resizable vertical splitter** (`localStorage`-persisted, double-click to reset).
- **Mechanical guard indicators** propagated upward through the entire tree (domain, file, and rule leaf after `ID`) using a fixed-width CSS Grid slot so tabular alignment never shifts.
- **Drag-and-drop with stable IDs:** reordering within a file or deleting a rule keeps existing IDs unchanged; moving a rule to another file assigns the next free number (`max + 1`) in the target prefix and updates cross-references.
- **Explicit two-pass renumbering (`01..N`):** toolbar action with confirmation dialog that updates all references across `.md` and `tools/*.py` without swap/chain collisions.
- **Rule card layout:** Title, formulation, green **`НАДО`** (Do) above red **`НЕЛЬЗЯ`** (Don't), and live **Mechanical Check** Python snippet card extracted directly from `@guard("ID")` in `tools/check-project.py`.
- **`README.md` & `AGENTS.md` editor:** root and per-domain docs (including `09_Automatable_Guards/README.md`) with **Edit / Split / Preview** modes.
- **Live Git Diff & validation:** inspect `git diff`, copy to clipboard for AI review, and run `tools/check-constitution.py`.

## Prerequisites

- [.NET 11 SDK](https://dotnet.microsoft.com/) (`11.0.101` or compatible; see `global.json`).
- `NaWebUI.Core`, `NaWebUI.Tooltip`, `NaWebUI.Shell` (`0.1.0`) from your configured NuGet source. Copy `NuGet.Config.example` to `NuGet.Config` and adjust the local feed path (local `NuGet.Config` is git-ignored).
- Python 3 (for running `tools/check-constitution.py` and `tools/check-project.py` from `NaDevLaw`).

## Quick Start

```cmd
RunEditor.cmd
```

Default URL: `http://127.0.0.1:5185`. `RunEditor.cmd` opens your browser automatically (`set NADEVLAW_OPEN_BROWSER=0` to disable).

Or run directly with the .NET CLI:

```powershell
dotnet run --project src/NaDevLaw.Editor/NaDevLaw.Editor.csproj -- --urls http://127.0.0.1:5185
```

### Data Repository Resolution (`NaDevLaw`)

The editor locates the `NaDevLaw` Markdown repository in strict priority order:
1. CLI argument `--repo <path>` (or `--repo=<path>`).
2. Environment variable `NADEVLAW_REPO`.
3. Configuration key `LawEditor:RepositoryPath` (or env var `LawEditor__RepositoryPath`).
4. Automatic sibling discovery (`../NaDevLaw` containing `00_CORE_INVARIANTS.md`, searching upward from the working directory and build directory).

## Verification

```powershell
dotnet build NaDevLaw.Editor.slnx -c Release
dotnet test NaDevLaw.Editor.slnx -c Release --no-build
python ../NaDevLaw/tools/check-project.py .
```

## License

[MIT](LICENSE)
