# CLAUDE.md

@AGENTS.md

## Claude-specific notes

- **Talk to the user in Italian**; write code, comments, commits and docs in English (UI strings in both `it` and `en` `.resx`).
- **Know which machine you are on.** Check the platform first:
  - macOS: you can build everything and run `Core.Tests`, but you cannot run the GUI, WMI, pnputil, WUA, BitLocker or Task Scheduler code. Do not claim such code "works": say it compiles and ask the user to verify on the XPS/HP using the `windows-test-runbook` skill.
  - Windows (Dell XPS): you may run read-only commands (`pnputil /enum-devices`, `pnputil /enum-drivers`, `Get-CimInstance Win32_PnPSignedDriver`, `Get-ComputerInfo`) freely.
- **Never run anything that changes the system** without asking the user first in that turn. This includes installing or removing drivers, `pnputil /add-driver /install`, creating restore points, enabling System Restore, BitLocker commands (`manage-bde`, `Suspend-BitLocker`, `Add-BitLockerKeyProtector`), firmware tools, hiding WU updates and creating scheduled tasks. Prefer `--dry-run`.
- **Never print, log or store a BitLocker recovery key** in the conversation, files or test fixtures. Use obviously fake keys (`000000-000000-…`) in tests.
- Respect [docs/SPEC.md](docs/SPEC.md): if a request contradicts it, point out the conflict and ask whether to update the SPEC.

## Agents and skills in this repo

| Name | Kind | Use it when |
|---|---|---|
| `safety-reviewer` | agent | After any change to install / elevation / download / firmware / BitLocker / restore point / WU hiding code. |
| `accessibility-reviewer` | agent | After any change to XAML, view models that drive UI state, or CLI output formatting. |
| `catalog-researcher` | agent | Before writing a new provider: researches the official catalog format and URLs and returns a spec + where to get a real sample. |
| `add-driver-provider` | skill | Adding or extending a driver source (Dell, HP, WU, Intel…). |
| `localize` | skill | Adding or changing user-visible strings. |
| `windows-test-runbook` | skill | Producing the manual test checklist the user runs on the XPS (Win 11) and HP (Win 10). |

Run reviewers on the diff, not on your summary of it. Before declaring a feature done, run `dotnet build` and `dotnet test --project tests/FenoUpdater.Core.Tests` and report the real output.
