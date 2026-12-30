# NaDevLaw.Editor

> **Язык:** [English](README.md) | Русский

Лёгкий локальный редактор инженерной конституции [NaDevLaw](https://github.com/NaBrIks/NaDevLaw) поверх исходных `.md` файлов **без базы данных** (`.NET 11` Blazor Interactive Server + [`NaWebUI`](https://github.com/NaBrIks/NaWebUI)).

![NaDevLaw.Editor — редактор инженерной конституции NaDevLaw](docs/images/nadevlaw-editor-cover.jpg)

## Возможности (v0.1.0)

- **Навигация в верхней панели** (без пустого левого сайдбара): Редактор правил, Git Diff и проверка, Настройки.
- **Сворачиваемое дерево** (`Домен` → `Файл` → `Правило`, по умолчанию свёрнуто) с кнопками **Развернуть всё / Свернуть всё**, живым поиском (автораскрывает найденные ветки), счётчиком строк (`NN/150`) и **изменяемой шириной** (`localStorage`, двойной клик — сброс).
- **Индикатор механической проверки** по всему дереву вверх (домены, файлы и листики правил сразу после `ID`) в фиксированном CSS Grid-слоте без поломки табличности.
- **Drag-and-drop со стабильными ID:** перестановка внутри файла и удаление правила не сдвигают существующие номера; перенос в другой файл выдаёт следующий свободный номер (`max + 1`) нового префикса и обновляет ссылки.
- **Явная двухпроходная перенумерация (`01..N`):** кнопка в тулбаре с подтверждением устраняет пропуски и безопасно обновляет все ссылки в `.md` и `tools/*.py`.
- **Карточка правила:** заголовок, формулировка, зелёный блок **`НАДО`** над красным **`НЕЛЬЗЯ`**, плюс карточка **«Механическая проверка»** с точным Python-кодом из `@guard("ID")` в `tools/check-project.py`.
- **Редактор `README.md` и `AGENTS.md`:** корневые и доменные документы (включая `09_Automatable_Guards/README.md`) с режимами **Редактор / Оба / Просмотр**.
- **Живой `Git Diff` и проверка:** просмотр `git diff`, копирование в буфер для ревью ИИ-агентом и запуск `tools/check-constitution.py`.

## Требования

- [.NET 11 SDK](https://dotnet.microsoft.com/) (`11.0.101` или совместимый; см. `global.json`).
- Пакеты `NaWebUI.Core`, `NaWebUI.Tooltip`, `NaWebUI.Shell` (`0.1.0`) из настроенного NuGet-источника. Скопируйте `NuGet.Config.example` в `NuGet.Config` и укажите путь к локальному фиду (`NuGet.Config` добавлен в `.gitignore`).
- Python 3 (для запуска `tools/check-constitution.py` и `tools/check-project.py` из `NaDevLaw`).

## Быстрый запуск

```cmd
RunEditor.cmd
```

Адрес по умолчанию: `http://127.0.0.1:5185`. При запуске через `RunEditor.cmd` браузер открывается автоматически (`set NADEVLAW_OPEN_BROWSER=0` — отключить).

Либо напрямую через CLI:

```powershell
dotnet run --project src/NaDevLaw.Editor/NaDevLaw.Editor.csproj -- --urls http://127.0.0.1:5185
```

### Поиск пути к данным (`NaDevLaw`)

Приоритет поиска репозитория с `.md` файлами:
1. Аргумент CLI `--repo <путь>` (или `--repo=<путь>`).
2. Переменная окружения `NADEVLAW_REPO`.
3. Ключ конфига `LawEditor:RepositoryPath` (в т.ч. переменная `LawEditor__RepositoryPath`).
4. Автопоиск соседней папки `NaDevLaw` (проверяет `00_CORE_INVARIANTS.md` вверх от каталога запуска и каталога сборки).

## Проверка

```powershell
dotnet build NaDevLaw.Editor.slnx -c Release
dotnet test NaDevLaw.Editor.slnx -c Release --no-build
python ../NaDevLaw/tools/check-project.py .
```

## Лицензия

[MIT](LICENSE)
