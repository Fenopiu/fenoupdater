---
name: localize
description: Add, change or review user-visible strings in Feno Updater (GUI and CLI) in English and Italian via .resx resources, including accessible names and plain-language wording. Use whenever a change introduces or edits text a user can see or hear.
---

# Localize strings

Languages: `en` (neutral, `Strings.resx`) and `it` (`Strings.it.resx`). Both files must always have the same keys.

## Where
- Core messages (errors, plan summaries, source labels): `src/FenoUpdater.Core/Resources/Strings*.resx`
- GUI-only text: `src/FenoUpdater.Gui/Resources/Strings*.resx`
- CLI-only text (help, prompts): `src/FenoUpdater.Cli/Resources/Strings*.resx`

## Rules
1. **Key naming:** `Area_Element_Purpose`, e.g. `DriverRow_UpdateButton_AccessibleName`, `Firmware_Disclaimer_Checkbox`.
2. **Whole sentences with placeholders**, never concatenation: `"Update {0} to version {1}"` / `"Aggiorna {0} alla versione {1}"`. Add a `<comment>` describing each placeholder.
3. **Plain language** for simple mode: "Video card", not "Display adapter"; technical terms only in advanced mode. Italian follows the Windows 11 Italian UI style: informal second person and imperatives ("Aggiorna", "Riavvia ora", "Vuoi creare un punto di ripristino?"). Keep the tone the same across the app.
4. **Accessible names** are strings too: contextual (include device and version), no "button"/"pulsante" suffix (the screen reader says the role).
5. **Safety texts** (disclaimer, BitLocker, power, source change) must say what happens, why, and what the user can do. Show both language versions to the user for approval before committing: they are product decisions.
6. Numbers, dates and versions are formatted with the current culture, except versions (`23.40.0.5`), which stay invariant.
7. CLI `--json` output keys are never localized; human-readable CLI output is.

## Checklist
- [ ] Key added to both `Strings.resx` and `Strings.it.resx`
- [ ] No hard-coded user-visible text left in XAML/C# (`grep -n 'Content="[A-Za-z]' src/FenoUpdater.Gui` as a quick check)
- [ ] Placeholders match in both languages
- [ ] Build passes (resx generator)
