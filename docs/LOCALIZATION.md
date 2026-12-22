# Localization

FrameShift 1.22.0 was published on 8 November 2026 with one application and installer
in English, simplified Chinese, Spanish, Brazilian Portuguese and Russian. Since 1.24.0, French, Japanese and Indonesian are also available. English is the fallback
for development builds, missing installation defaults and unsupported language values.
Only display culture is selected; numeric
parsing, CLI options, model IDs, persisted values, FFmpeg parameters and output
naming retain their existing contracts.

## Contributor workflow

For a non-developer, start with the [translation guide](TRANSLATING.md) and
[glossary](TRANSLATION_GLOSSARY.md). Maintainers use the
[contribution and maintenance procedure](TRANSLATION_MAINTENANCE.md) to prepare
bundles, retain reviewed baselines, inspect changes and validate packaged resources.
These tools do not enable languages or certify human acceptance automatically.

## Contribution and integration

The simplified Chinese wording and narrow ActionsPanel layout correction originate
from [zhazhayu01/FrameShift](https://github.com/zhazhayu01/FrameShift), commit
[`f078b0c3490ae43abba807bba24692df8ef446da`](https://github.com/zhazhayu01/FrameShift/commit/f078b0c3490ae43abba807bba24692df8ef446da),
based on FrameShift 1.21.1 (`b777b55`). The fork's GPL-3.0 contribution is adapted
into resource files instead of replacing English literals in the maintained code.
General fixes made after its base are preserved. Additional wording covers those
fixes and the language preference. Original third-party licence texts are unchanged.

The Spanish translation uses the existing English resources and the same shared
catalog. Neutral `es` covers regional preferences such as `es-ES`, `es-MX` and `es-AR`.
Brazilian Portuguese uses `pt-BR` and the native label `Português (Brasil)`; its
installer identifier is `brazilianportuguese`. Generic `pt` and `pt-PT` remain
unregistered and fall back to English; no other Portuguese variant is enabled.
Russian uses neutral `ru` and the native label `Русский`, with the installer alias
`russian`. Regional preferences such as `ru-RU`, `ru-BY` and `ru-KZ` resolve to `ru`.
All eight READMEs link to each other. Inno Setup translations retain their own
upstream credits; see [installer language sources](../installer/Languages/README.md).

## Language selection

- `Core/Localization/AppLanguages.cs` is the application's supported-language catalog:
  canonical culture code, native display name and optional aliases (including Inno
  Setup language identifiers). **The current catalog registers English, simplified Chinese, Spanish, Brazilian Portuguese, Russian, French, Japanese and Indonesian.**
- Startup, preferences and the subtitle worker resolve languages through that catalog.
  Matching ignores case and accepts regional parent cultures, such as `en-GB` -> `en`.
  Empty, invalid or unregistered languages fall back to English. Adding a resource
  file alone does not enable a language in the application.
- Settings builds its choices from the catalog and saves the selected culture code;
  it has no per-language index or display-name conditional to extend.
- The installer offers all eight languages. Its custom
  pages, component captions, model instructions and optional Explorer entries use
  that selection.
- The installer language takes precedence once per user after installation or upgrade. Otherwise the application reads the saved preference, then the installation default, then English. It initializes before action catalogs,
  forms and background work are created.
- Settings can save any registered language for the next application launch. The
  selector shows the saved choice, including a change pending restart. Already open
  windows and action catalogs are not rebuilt. Changing the language also updates
  existing Explorer menu captions automatically, including AI and frame submenus.
  Machine-wide menus require Windows administrator authorization and change for all
  accounts; per-user menus are updated in the original account. Only captions for
  this executable are changed, preserving commands, icons and installed components.
  Settings reports cancelled authorization or failure without discarding the saved
  application language. Selecting another language and then the desired language
  retries the synchronization. Re-running the installer sets menu captions again.
  Synchronization starts only after the language preference is successfully saved.
  If saving fails, Settings keeps menus unchanged, restores the previous selection
  and displays an error in the active language; choosing the desired language again
  retries after the settings file becomes writable.
- The subtitle worker receives `FRAMESHIFT_UI_LANGUAGE` in its child environment.
  This changes its progress text without changing request/response protocol fields
  or the language it recognizes in media.

## Maintaining translations

The independent [translation export/check tool](../tools/FrameShift.LocalizationTool/README.md)
provides a semicolon-separated UTF-8 CSV for each existing language and validates
returned files without modifying project resources or the installer. Lot 2 adds
a preview-first import command with backups, rollback and linked Explorer captions;
only an explicit apply writes existing translations. It does not enable new languages.
See its guide for spreadsheet
text import, variables, incomplete work and stale-source diagnostics.

`Core/Localization/Strings.resx` is the English source. `Strings.zh-CN.resx`,
`Strings.es.resx`, `Strings.pt-BR.resx` and `Strings.ru.resx` contain the simplified
Chinese, Spanish, Brazilian Portuguese and Russian translations. `L.Get` retrieves text;
`L.Format` formats numbered arguments. Add matching keys to all resources, retaining
each argument and its numeric format. Keep filenames, identifiers, state keys,
regular expressions, raw FFmpeg diagnostics and processing parameters outside them.
Display labels for enums and choices are separate from their stored values.

Find Loop, published in 1.23.0, uses translated `Loop_*` resources in all eight languages, including candidate columns/assessments, accessibility instructions,
preview and search status, color/HDR decisions, disk/cancellation errors and CLI
validation. Sensitivity labels are translated while their selection indexes still
map to `LoopSensitivity`. Numeric export values, native bounds and candidate IDs
remain invariant. Candidate duration cells retain numeric values for sorting and
use a localized display format. The original 1.22 catalog entries are unchanged.
Multilingual UI tests use a comma-decimal numeric culture to check that translated
candidates still produce the exact same CLI values and native bounds.

`ExplorerMenu_*` resources retain the installer's existing translations. The small
Windows helper maps known installed menu paths to these resources; tests check all
registered languages against the Inno messages and verify that only captions change.
Add a mapping and matching resources when adding an Explorer action. The privileged
command accepts only a registered language code, derives its own paths and exits
before normal application startup; it never accepts registry paths or payload files.

The worker links `Core/Localization/*.cs` and `Strings*.resx` automatically, with
stable resource names. Neither project gains a package dependency. Chinese, Spanish,
Brazilian Portuguese and Russian Inno Setup language files are checked into
`installer/Languages` with their provenance,
instead of relying on a modified compiler installation. FrameShift custom messages
are maintained in `installer/Languages/FrameShift.<code>.iss` and included explicitly
inside the main script's `[CustomMessages]` section. Standard upstream `.isl` files
and technical `AppLanguage` markers are not edited through translation CSVs.

Tests check exact resource coverage and format arguments for **every registered
translation**, catalog/installer agreement, aliases and regional fallbacks, unchanged
numeric culture, Unicode paths, stable action IDs, Settings choices and narrow
Chinese/Spanish/Brazilian Portuguese/Russian button layouts. Release packaging must include each registered language's satellite
assemblies for both the app and worker.
Screenshots can be saved by setting `FRAMESHIFT_LOCALIZATION_SCREENSHOTS` when
running the targeted localization tests. Hidden rendering does not establish actual
high-DPI, screen-reader, Explorer or installation acceptance.

## Adding a future language

For example, a future French release would require these focused changes; **French
is not enabled or distributed in 1.22**:

1. Copy `Strings.resx` to `Strings.fr.resx` and translate the display values, preserving
   keys, arguments and format specifiers. Keep draft translations on a separate branch
   until they are ready to ship.
2. Add `new("fr", "Français", "french")` to `AppLanguages.Supported`. The last value is
   the corresponding Inno Setup identifier. The settings selector, preference loading,
   regional matching (`fr-CA` -> `fr`) and worker language forwarding then use this entry.
   No form logic or per-language project-file entry is needed.
3. In `installer/FrameShift.iss`, add the Inno `[Languages]` entry, its
   `french.AppLanguage=fr` marker and all corresponding `[CustomMessages]` translations.
   Vendor any required `.isl` with its provenance under `installer/Languages`. Inno's
   explicit configuration is retained; no generator or runtime dependency is introduced.
4. Run the localization tests and canonical Release build. The registered-resource
   tests automatically include the new language, and installer/catalog mismatches fail.
   Check both app/worker satellites, installed Explorer captions and actual layouts,
   fonts, keyboard access and longer text before distributing that language.

This mechanism selects supplied translations; it does not generate them. Languages
requiring right-to-left layouts or additional plural forms need their corresponding
UI/wording work and acceptance rather than just a new culture code.
