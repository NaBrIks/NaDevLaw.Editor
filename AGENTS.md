# AGENTS.md — NaDevLaw.Editor

Application profile: `small-tool` (local flat-file Blazor Interactive Server editor for `NaDevLaw` Markdown rules, no database, default URL `http://127.0.0.1:5185`).

## Reading Order

1. `NaDevLaw` constitution (`https://github.com/NaBrIks/NaDevLaw` or sibling `../NaDevLaw`): `AGENTS.md` and `00_CORE_INVARIANTS.md`.
2. `docs/ui-principles.md` (local copy of the UI standard).
3. `agents/documentation.md` (documentation genres, naming, and bilingual rules).

## Project Rules

- Target framework: `.NET 11` (`net11.0`), Blazor Interactive Server only (no WebAssembly, no database).
- Shared UI is consumed via NuGet packages (`NaWebUI.Core`, `NaWebUI.Tooltip`, `NaWebUI.Shell`). Keep machine-specific feeds in untracked `NuGet.Config` (template: `NuGet.Config.example`).
- Strict 1 public type per `.cs` file, max 500 lines per `.cs`, no `<NoWarn>`, no empty `catch`.
- Use only Tabler icon classes present in `NaWebUI.Core/wwwroot/icons/tabler-icons.css`, `data-tooltip` (never paired with native `title`), semantic `--na-*` CSS tokens, zero toast/alert banners, zero layout shift.
- Drag-and-drop keeps rule IDs stable within a file; cross-file moves assign `max + 1` in the target prefix; full sequential renumbering (`01..N`) is an explicit two-pass action updating `.md` and `tools/*.py`.
- Public-repo hygiene: never commit personal local paths, hostnames, private repo names, credentials, or local `NuGet.Config`.
- Verify before committing: `dotnet build`, `dotnet test`, and `python ../NaDevLaw/tools/check-project.py .`.
