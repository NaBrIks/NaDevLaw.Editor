# Documentation Layout

This repository follows the **NaBrIks** documentation standard: documents are organized by **lifecycle (genre)** rather than topic, and each dated file declares its genre twice (folder + prefix).

## Folders and Genres

| Folder | Prefix | Language | Purpose | Lifecycle |
|---|---|---|---|---|
| `agents/` | — | **English only** | Mandatory rules for AI agents (must match current code) | Updated with code |
| `docs/adr/` | `ADR_` | `.md` (EN) + `.ru.md` (RU) | Accepted architecture decisions | **Immutable** (supersede with new `ADR_`) |
| `docs/plans/` | `PLAN_` | `.md` (EN) + `.ru.md` (RU) | Work plans with status (`in progress` / `closed`) | Updated during work |
| `docs/ideas/` | `IDEA_` | `.md` (EN) + `.ru.md` (RU) | Early proposals and notes | Promoted or discarded |
| `docs/reviews/` | `REVIEW_` | `.md` (EN) + `.ru.md` (RU) | Point-in-time fresh-eyes audits | **Immutable** |
| `docs/` | `readme_` | `.md` (EN) + `.ru.md` (RU) | Living user/developer guides (`docs/ui-principles.md` is synced from `NaWebUI`) | Updated to stay accurate |

## Naming and Collisions

- Dated files: `GENRE_YYYYMMDD_<zone>_<short-name>.md` and `.ru.md`.
- Same-day collisions: `YYYYMMDD-2`, `YYYYMMDD-3` (check `git log --all`).
- Do not use `DESIGN` in filenames or genres.
- Rename tracked documents using `git mv`.
- Closed `<zone>` list: `core`, `ui`, `docs`, `tests`, `build`.
