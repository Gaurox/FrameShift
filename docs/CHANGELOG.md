# Changelog

## 1.25.1

Published 18 December 2026. [Public release](https://github.com/Gaurox/FrameShift/releases/tag/v1.25.1).

- Fixed SDR color matrix, range and metadata preservation when encoding RIFE-interpolated and AI-upscaled videos.

## 1.25.0

- Added optional local BRIA RMBG 3.0 background removal with manually installed weights and a CUDA-enabled Python environment. The Explorer menu shows BRIA's 32 GB+ VRAM recommendation. RMBG 3.0 and Fibo 2.0 Edit Turbo are user-supplied under CC BY-NC 4.0; commercial use requires a separate BRIA agreement. [Notices](../THIRD_PARTY_NOTICES.md).

## 1.24.1

- Improved video trimming performance and reliability.
- Fixed audio synchronization and track handling in common video workflows.
- Improved compatibility with more video files and system configurations.
- Prefer NVENC for qualified H.264 exports and offer experimental CUDA for General v3 ×4 and AnimeVideo v3 ×2 upscaling.
- [Detailed correction inventory](RELEASE_NOTES_1.24.1.fr.md) and [media audit](AUDIT_ENCODAGES_APRES_CORRECTIFS_2026-11-20.html).

## 1.24.0

Released on 11 November 2026 after owner acceptance.
Publication: [v1.24.0](https://github.com/Gaurox/FrameShift/releases/tag/v1.24.0).
See the [release notes](RELEASE_NOTES_1.24.0.md) and
[qualification](RELEASE_QUALIFICATION_1.24.0.md).

- Add **Balance volume** for video and audio files, with Light, Moderate (default)
  and Strong / Night mode intensities. Reduce differences between quiet dialogue
  and loud scenes across the entire mix, processing every audio track.
- Process audio in a single FFmpeg pass and copy video without re-encoding.
  Retain subtitles, chapters, attachments, metadata and stereo/surround layouts.
- Expose the action in the main window, CLI and selectable Explorer components,
  translated into all five existing application and installer languages.
- Preserve adjacent unique outputs and cleanup on failure or cancellation.
- Add French, Japanese and Indonesian throughout the application, subtitle worker,
  Explorer captions and installer, for eight selectable languages. Include the
  offline CSV contribution, validation, import and maintenance workflow.
- Apply the installer language to application windows on the next launch after
  an upgrade or reinstall, even when an older personal language was saved. Apply
  it once per user; subsequent language changes in Settings remain effective.
- Add a dedicated transparent, multi-resolution Balance volume icon for the
  audio/video Explorer menus and the action dialog.

## 1.23.0

Released on 10 November 2026 with the owner-approved English
[release notes](RELEASE_NOTES_1.23.0.md), qualified installer and SHA-256.
Publication: [v1.23.0](https://github.com/Gaurox/FrameShift/releases/tag/v1.23.0). The installer is built from clean application source
`5b60911`; release-documentation commits do not change its binaries. The owner
accepts the tested scope; unexecuted scenarios remain recorded in the
[qualification](RELEASE_QUALIFICATION_1.23.0.md).

- Enlarge Cut Video and fit the standard/advanced Find Loop view to its contents
  on context changes, first results and advanced toggles, bounded by the current
  working area. Preserve a usable preview and pinned
  footer, with scrolling on short screens. Stabilize candidate selection through
  reserved normal message geometry, buffered controls, idempotent reselection,
  stable stop/progress slots and atomic preview-image replacement.

- Add a C#/.NET 8 Native AOT handler for the classic x64 Explorer video menu,
  exposing the complete selected command set and flattening the specific-frame
  extractions. Preserve component selection, five languages and Cut Video's Find
  Loop entry. Native COM checks are isolated; actual Explorer and installer
  acceptance remain pending. Content-addressed DLLs avoid replacing loaded builds.
- Extend that handler to classic/AI video, audio and image menus, plus PDF OCR,
  inserting FrameShift and FrameShift AI consecutively. Preserve all fixed
  AI model arguments, component subsets, translations and actual format support;
  migrate the earlier video-only candidate without retaining its registration.

- Integrate the preserved Find Loop work into Cut Video on top of published
  multilingual 1.22.0: natural search, forward/backward loops, native timings,
  silent previews and queued candidate exports.
- Preserve 1.22 translations and servicing fixes; translate all new Find Loop
  display text into the five supported languages, including controls, candidates,
  progress, accessibility, color/HDR messages and errors. Windows/installer
  acceptance limits remain recorded in the qualification report.

## 1.22.0

Released on 8 November 2026 after owner acceptance and publication authorization. GitHub tag: `v1.22.0`.
English/simplified Chinese/Spanish/Brazilian Portuguese/Russian application and installer, plus
the six general correction lots. **Find Loop is reserved for 1.23.** See the
[release notes](RELEASE_NOTES_1.22.0.md), [qualification](RELEASE_QUALIFICATION_1.22.0.md)
and [preserved branch plan](RELEASE_PLAN_1.22_1.23.md).

- English, Chinese, Spanish, Brazilian Portuguese and Russian display resources, language preference applied on next launch,
  translated installer/Explorer menus and corrected narrow action-list layout.
- Reopening Settings retains the saved next-launch language, allowing a pending
  choice to be changed back before restarting the application.
- Changing the language in Settings automatically updates existing Explorer menu
  captions, requesting administrator authorization for machine-wide changes and
  reporting cancelled or failed updates without losing the application preference.
- Explorer menus change only after the language preference is saved successfully.
  A failed save restores the previous selection and displays a translated error.
- Security servicing: SDK 8.0.427 and bundled .NET/Windows Desktop 8.0.33,
  PKCS 8.0.2, and pinned FFmpeg/FFprobe with the MP4 stack-exhaustion and HDR10+
  metadata fixes. Clean checkouts extract the verified tools offline from a ZIP.
- A small shared language catalog drives preferences and Settings; the worker includes
  translation resources automatically. English, simplified Chinese, Spanish, Brazilian Portuguese and Russian ship in 1.22.
- Media integrity, cancellation, bounded image/PDF/audio memory, batched queues,
  cancellable folder imports and successful upscale tile reuse.
- Protected model paths and bounded/coordinated downloads, safe installer cleanup,
  restricted local pipes and bounded FFmpeg/FFprobe captures.

## 1.21.1

Published on 7 October 2026 after owner authorization. GitHub tag: `1.21.1`. The public installer download matches the tested build's SHA-256. This patch fixes noise-removal setup and modal closure/cancellation. The owner reports that Remove Noise appears corrected; the other installed checks remain open. See the [release notes](RELEASE_NOTES_1.21.1.md) and [qualification report](RELEASE_QUALIFICATION_1.21.1.md).

- **Remove Noise.** Fixed audio/video settings dialogs remaining stuck on "Closing..." after Denoise or Cancel. Final closure is posted after the cancelled WinForms closing event; preview cancellation still waits for active work before cleanup.
- **Remove Noise models.** Check and offer to download DeepFilterNet3 before opening the audio/video settings dialog, so Preview is available without manually installing ONNX files.
- **Model download cancellation.** Defer the final modal close when cancellation finishes inline, preventing the shared download dialog from remaining open after a close request.
- **Preview cleanup.** Cut Video and Crop Image now keep repeated close requests cancelled until preview work finishes, then post their final modal result. Regression tests cover all 13 dialogs with deferred work or cleanup.

## 1.21.0

Published on 5 October 2026 after owner authorization. GitHub tag: `1.21.0`. The public installer download matches the accepted build's SHA-256. See the [release notes](RELEASE_NOTES_1.21.0.md) and [qualification report](RELEASE_QUALIFICATION_1.21.0.md).

- **Extract Text.** Added local OCR for PNG, JPG/JPEG, WebP, BMP and PDF through the hub, Explorer's optional AI component and `--action extract-text`. A compact English WinForms picker selects PP-OCRv6 Small/Tiny and TXT, JSON or searchable PDF output, with PDF page ranges and expandable layout, source, DPI, rotation and device options.
- **PDF handling.** Existing native text is reused; scanned and mixed pages are rendered one at a time with PDFium. The searchable PDF preserves the complete source document and adds an invisible Unicode text layer to selected pages. TXT supports line breaks or paragraph grouping and optional page markers; JSON carries page geometry, text source and confidence.
- **Column reading order.** Corrected narrow two-column gutters and compact full-width section margins so brochure text is read down each column rather than alternating between columns. Regression coverage uses the reported brochure's actual OCR bounds and checks both pixel and PDF-point coordinates.
- **Oversized PDF pages.** Automatically reduce OCR rendering DPI for individual oversized pages while preserving the 32-million-pixel limit, original page sizes and search-layer coordinates. Log effective quality and flag adjusted pages in the completion message instead of failing a usable document.
- **Local models.** Both full Apache-2.0 packages download from the pinned FrameShift HF revision, including dictionaries, provenance and licence files, with size and SHA-256 verification and repair. No OCR weights are bundled. CPU and DirectML inference, rotated/cropped PDF geometry, safe unique outputs, cancellation and cleanup have dedicated coverage.
- **Windows and packaging.** Explorer launches share one OCR picker/queue and preserve later invocations' explicit options. The installer adds OCR image/PDF menus, bundles PDFium and its third-party notices, and recognizes the safely owned nested OCR model caches during optional uninstall cleanup.

## 1.20.1

Published on 3 October 2026 after owner authorization. GitHub tag: `1.20.1`. The Six Labors Community licence is validated. Canonical Release build results, verified installer download and remaining installed qualification are recorded in [the release report](RELEASE_QUALIFICATION_1.20.1.md).

- Removed the setup's registry-driven uninstaller launch. Existing machine installations remain updatable; uninstall through Windows Settings. Legacy per-user installations are reported separately.
- Upgraded ImageSharp from 3.1.12 to 4.1.2; updated the app, test and UI sample lockfiles and the affected BMP encoder API. Restricted file decoding to PNG, JPEG, WebP and BMP, preserving ICC profiles and pixel colors. The owner's Community licence is accepted by the official validator. Debug checks and the full Release suite pass, including the ten local-model P1 inference cases.
- Media outputs are written in exclusively created adjacent workspaces and published without replacement. Collisions choose a new numeric suffix; failure and cancellation clean owned workspaces. WAV headers are finalized before multi-stem publication, and earlier published stems survive later failures.
- Preserved long Windows and UNC paths during exclusive workspace creation. Added collision, cancellation, NTFS access-denial, partial WAV and real BMP/rawvideo inference coverage; concurrent publication also verified across processes, junctions and loopback UNC.
- Subtitle diagnostics also publish without replacement; diagnostic failure preserves the completed subtitles, and foreign `.tmp` files are no longer removed.
- Pinned SDK 8.0.425 and the self-contained 8.0.31 runtime. Packaging checks app/worker runtime manifests, runtime binaries and ImageSharp 4.1.2 before Inno Setup. The full canonical Release chain passes: 690 tests passed, five unavailable Whisper integrations skipped, no failures, verified self-contained payload and installer built. Direct apphost startup and sequential/concurrent image exports pass; unexecuted installed qualification remains an explicit limit of the authorized publication.

## 1.20.0

Published on 2 October 2026 after owner acceptance of the tested installer. GitHub tag: `1.20.0`.

- **Shared Windows UI.** Migrated all 36 audited windows to the common WinForms layout contract: measured headers and sections, consistent margins and action buttons, content-sized compact dialogs, persistent commands and scrollable options when space is limited.
- **DPI handling.** The application now uses `PerMonitorV2` in Debug and Release. Editor rails adapt to the available width, window limits follow the current monitor, and media coordinates remain independent of presentation scaling. Installed DPI and multi-monitor qualification is recorded separately in phase G.
- **Practical editor layouts.** Preserved Cut Video's selection controls beneath the preview, aligned resize/PDF fields, improved speed/interpolation presets, restored the compact radio-based subtitle picker, and refreshed compression and icon conversion layouts.
- **Progress and errors.** Harmonized the file list and selection, added a readable multiline details area below the queue with copy/current-task commands, and retained queue removal and cancellation behavior.
- **Keyboard, themes and resources.** Improved focus handling, native option states, readable theme contrasts, and full metadata consultation/copy. Fixed owned native icon cleanup and isolated WinForms tests and process-wide preferences.
- **Editor lifetime.** Corrected close/cancel during preview preparation, including Create GIF and Crop Video, and protected asynchronous image imports and late preview results from disposed controls.

## 1.19.1

Published on 1 September 2026.

- **Crop ratios.** Added the `3:4`, `3:2`, and `2:3` presets to Crop Image and Crop Video.

## 1.19.0

Prepared for release.

- **Join Videos.** Added the single-track `join-videos` action. Its WinForms editor accepts multiple clips (including repeated occurrences), exposes received/natural-name/creation-date/modification-date/custom ordering, and previews thumbnails and durations on a horizontal drag-reorder timeline. The complete timeline always fills 100% of the visible bar, with each segment sized from its share of the total duration and a small usability floor for extremely short clips. Transitions, trimming, and advanced editing remain deliberately excluded. The editor also accepts files dropped directly onto the open window — showing the same insertion marker used for internal drag-reorder and inserting at that exact position while Custom order is active — supports `Delete` and `Ctrl+Left`/`Ctrl+Right` for quick removal/reordering plus a `Clear all` reset, defaults to and remembers the last deterministic sort choice (natural file name by default) between sessions, and flags a mismatched resolution or missing audio for a clip in its tooltip.
- **Safe media strategy.** FrameShift performs direct FFconcat stream copy only when a targeted FFprobe signature establishes a conservative match. Otherwise SDR clips are normalized automatically to adjacent unique `_joined.mp4` H.264/AAC output, using the first clip's display resolution/orientation with aspect-preserving black padding and generated silence for clips without audio. Mixed HDR/SDR or HDR needing normalization is refused clearly in v1.
- **Windows integration.** Explorer gets a `Join videos` video component with the Player multi-select model. Independent Explorer invocations are coalesced by the existing small mutex/named-pipe pattern before the editor opens; its received ordering remains explicitly provisional. Hub launches preserve queue order, and headless CLI can force `--join-mode auto|copy|normalize`.
- **Operational contract.** Join runs as one ProgressForm operation, all FFmpeg/FFprobe work stays behind the runners, and failure/cancellation removes the output partial plus the action-owned temporary concat/filter files. Added unit and WinForms coverage for modes, duplicate order preservation, Explorer arrivals before/after handle creation, the Add videos button, planning, concat escaping, catalog/scope, registry, CLI parsing, timeline compatibility hints, drop-position insertion, and sort-order persistence, plus a real-FFmpeg integration test that normalizes two differently sized clips (one without audio) end to end.
- **Fix: normalization always failed.** The normalize pipeline passed its filter graph via `-filter_complex_script <file>`, an option the bundled FFmpeg 9 essentials build does not implement (`Unrecognized option`). Every join that could not use direct stream copy — i.e. any two clips without an identical signature — failed immediately with a misleading "selected codecs are not supported" message; two occurrences of the exact same file always worked because that path stays on direct copy. The graph is now passed inline via `-filter_complex`.

## 1.18.1

Prepared for manual testing.

- **Queue and batch stability.** The launcher preserves whole-queue scope, compression uses the shared batch session, and duplicate or removed occurrences remain independent through the final execution check.
- **AI video and cancellation.** RIFE and Upscale Video honor display orientation; FFmpeg/FFprobe, raw-video pipelines, ONNX forms, and Cut Audio now stop and clean up reliably on cancellation or close.
- **Bounded resource use.** Separate Audio streams chunks sequentially, while Remove Noise and video workflows reuse memory and validate media/disk requirements before expensive processing.
- **Release and installer hardening.** `build_installer.ps1` is the canonical tested release chain, publishing a self-contained `win-x64` payload with FFmpeg 9.0, pinned hashes, required licence notices, and verified Inno Setup output.
- **More trustworthy tests.** Process, queue, orientation, resource, release-chain, and subtitle integration tests are hardened; unavailable local subtitle assets are reported as skipped rather than false successes.

## 1.18.0

Prepared for release.

- **Extract specific frames.** `extract-frames` now supports `all`, `first`, `last`, and `keyframes` modes through `--frame-mode`. Omitting the option retains the historical all-frames contract exactly. First and last frames use unique adjacent PNG files; keyframes use a unique adjacent folder; partial outputs are cleaned on failure or cancellation.
- **Reliable keyframe and last-frame extraction.** Keyframes combine FFmpeg decoder keyframe skipping with `key=1` filtering for VP9/AV1 reliability. Last-frame extraction searches progressively from the end, falls back to a bounded-memory full decode, and only publishes the final PNG after a validated temporary file is ready on the same volume.
- **Explorer and batch integration.** The hub exposes `Extract all frames`; Explorer exposes that direct action plus `Extract specific frames` with First frame, Last frame, and Keyframes. Each queued batch item retains the mode from its own invocation.

## 1.17.0

Prepared for release.

- **System / Light / Dark appearance.** FrameShift now stores an independent UI preference in `%LOCALAPPDATA%\FrameShift\config\ui-settings.json`. `System` is the default and follows the current Windows apps theme; `Light` and `Dark` force the selected palette immediately. Invalid or unreadable UI settings safely fall back to `System`.
- **Shared WinForms theme.** The central palette, UI factory, painter, Windows title-bar chrome, menus, main-window controls, progress window, action forms, pickers, AI screens, and rich editors use the same effective palette. The standard DWM title bar follows the requested dark mode when Windows supports it, with a safe fallback otherwise.
- **Functional canvases preserved.** Video/image previews, PDF pages, crop masks and handles, transparency indicators, media overlays, and user-selected subtitle colors keep their functional rendering instead of being recolored by the UI theme.
- **Dark-mode readability.** Corrected the disabled Image to PDF ordering tiles, whose WinForms system text could be nearly black in dark mode. Native controls that remain readable with Windows-provided rendering, notably some ComboBox edit areas, stay native.
- **Installer startup.** Replaced the unsupported Inno Setup `{userprofile}` constant used by the AI-model folder safety check with the Windows `USERPROFILE` environment variable. The check of the selected FrameShift installation directory now runs only after that directory is initialized, preventing startup runtime errors.

## 1.16.1

Prepared for release.

- **C-01 — safe AI-model uninstall.** The uninstaller never deletes the configured models root or recursively deletes a model directory. It validates configured paths, rejects dangerous roots and protected locations, and removes only explicitly listed FrameShift artifacts from known directories carrying an ownership marker created when FrameShift created that directory. The directory itself is removed only with a non-recursive empty-directory operation. Any unknown file or subfolder — including one added while uninstalling — remains in place. Shared-folder neighbours, unmarked legacy model directories, and the selected root are preserved. Existing model folders from earlier versions without a marker remain untouched intentionally and can be removed manually by the user if desired.

- **Main application window (new drop-driven hub).** FrameShift now opens a real main window in addition to the Explorer right-click menu. Drag files in (or use `Add…`, or launch FrameShift with a file selection) and they collect into a left-hand queue; the right-hand panel shows only the actions that apply to what is queued or selected, grouped by type, with a per-action count of the files each would process. Actions are shown by union across the present file types (never an empty intersection), and each runs only on the subset it accepts. Single-file editors (crop, cut, rotate, resize, change speed, interpolate, remove object, etc.) enable only when exactly one compatible file is selected, while batch actions (convert, compress, remove background, upscale, separate audio, denoise, create subtitles, …) run on the whole matching selection. Each launch reuses the existing processing flow on the full selection in one pass, so batches are no longer limited by Windows Explorer's multi-file context-menu cap (the ~15-file limit on right-click actions). Type chips and a search box narrow what is shown.
- **Settings dialog.** The AI models folder controls that previously sat on the main window surface now live in a dedicated Settings dialog opened from the window's title bar. No change to behavior or the settings themselves.

- **Audio Separation — faster GPU pipeline.** The GPU (split) audio separation path now parallelizes the host-side STFT/iSTFT across independent units with reused work buffers, and moves ONNX tensors through their contiguous buffer instead of per-element indexers. The model, stem outputs, and DirectML → CPU fallback are unchanged, and separated audio is bit-for-bit identical. On a representative benchmark the host time per chunk dropped from ~365 ms to ~95 ms (about ×3.8); real-world gains vary by file and hardware. Memory use rises slightly from the reused buffers; VRAM is unchanged.
- **Remove Background — faster CPU pre/post processing.** The pixel-indexer loops in `BackgroundRemovalEngine` (tensor build, mask build, composite) have been replaced with `ProcessPixelRows` row-span access and direct `DenseTensor` buffer writes. Gains are significant on large images via the `fast` and BRIA paths (×5–×22 on those CPU phases); the `high-resolution` models remain CPU-inference-bound and are unaffected. No change to models, providers, quality, output naming, or behavior; output verified bit-for-bit identical.
- **Upscale Video — profiling and a small memory cleanup.** Per-phase profiling confirmed the `upscale-video` rawvideo pipeline is overwhelmingly bound by ONNX (DirectML) inference; frame copies, conversions, and FFmpeg I/O are a negligible share of total time, so no CPU-side change can meaningfully move wall-clock. Removed a redundant per-frame full-frame `.Clone()` in `UpscaleFrameProcessor` (the image is now handed to the caller directly, with an in-place resize on the target≠native path), lowering peak memory by ~23 MB on a representative clip. No change to models, quality, output naming, or behavior; upscaled output verified bit-for-bit identical.
- **Create Subtitle File — smaller subtitle worker.** `FrameShift.SubtitlesWorker` now references `NAudio.Core` instead of the full `NAudio` package, dropping the unused WinForms/WPF (`Microsoft.WindowsDesktop.App`) dependencies that `NAudio.WinForms` pulled in transitively. This trims about 90 MB from the installed worker footprint with no functional change; audio and video subtitle generation were validated after the migration.
- **Release payload hygiene.** Release publishing removes `.pdb` and `.dbg` symbol files after the application and worker are published, keeping debug artifacts out of the installer payload.

## 1.16.0

Prepared for later publication.

- **Create Subtitle File — internal subtitle model.** Subtitle generation now keeps a shared `SubtitleProject` / `SubtitleSegment` / `SubtitleWord` model with preserved word timings from the worker.
- **Create Subtitle File — new export targets.** The same subtitle model now feeds `Standard SRT`, `Advanced ASS Subtitle`, and `FrameShift Customization Project` (`.frameshift-subtitles.json`) without changing the default SRT behavior.
- **Create Subtitle File — versioned project format.** Added full `SubtitleProject` serialization in the FrameShift project format (`frameshift-subtitle-project`, v1) for later editing or re-export.
- **Create Subtitle File — ASS presets.** `Advanced ASS Subtitle` now supports `Classic`, `Word Highlight`, and `Progressive Reveal`. Dynamic presets use reliable word timings and automatically fall back to `Classic` when a segment alignment is not reliable.
- **Create Subtitle File — refined display start.** Dynamic ASS exports now keep the Whisper word timings as source of truth while allowing a conservative delayed cue display start when local audio onset clearly happens later. `SRT`, `ASS`, the serialized project, and `Add Subtitles to Video` all reuse the same shared display start.
- **Create Subtitle File — `Word Highlight` semantics.** No subtitle is shown during the preceding silence. At the refined start of the first spoken word, the full sentence appears immediately and the current word is highlighted; `Progressive Reveal` remains progressive.
- **Create Subtitle File — UI / CLI wiring.** The picker keeps `Standard SRT` as default, shows the ASS preset choice only when `Advanced ASS Subtitle` is selected, and the CLI now supports `--subtitles-format` plus `--subtitles-ass-preset` / `--ass-preset`.
- **Add Subtitles to Video — selectable track lot.** Added `add-subtitles-video` as a product action that muxes an external `.srt` subtitle file into a video as a selectable track. `MKV` keeps a native `subrip` subtitle track; `MP4/MOV/M4V` keep their container with `mov_text` when existing streams stay compatible; otherwise the action falls back to `MKV` to preserve streams more cleanly. The normal path copies existing video/audio streams without re-encoding, uses adjacent unique naming, and removes partial outputs on failure or cancellation. Minimal launcher wiring accepts `--subtitle-file` / `--subtitle-path` / `--srt-file` or opens a simple file picker when the option is missing.
- **Add Subtitles to Video — burn lot.** `add-subtitles-video` now also supports `Burn Subtitles Into Video` via `--subtitle-mode burn`. It accepts `.srt`, `.ass`, and `.frameshift-subtitles.json`, converts `.srt` / FrameShift projects to a temporary resolution-aware `.ass`, burns through FFmpeg, copies audio when compatible with the output container, and removes both partial outputs and temporary `.ass` files after failure, cancellation, or success.
- **Add Subtitles to Video — burn editor lot.** The burn workflow now opens a shared-helper WinForms editor with a real frame preview, simple time navigation, font / size / color / outline / shadow / position controls, shared ASS preset selection for `SRT` / FrameShift project inputs, and debounced FFmpeg/libass preview rendering with cancellation of obsolete refreshes. External `.ass` files stay in style passthrough mode and clearly disable non-applicable controls.
- **Add Subtitles to Video — animated preview and hardening lot.** The burn editor now adds a short animated preview loop generated from a temporary burn clip around the current position, then displayed as a lightweight looping preview without adding a new playback dependency. Burn preparation now uses display-aware subtitle layout for rotated videos, copies external `.ass` files to temporary working paths for safer Windows path handling, reads `.srt` text with a UTF-8 then Windows-codepage fallback, cleans preview clip / GIF artifacts on cancellation or refresh, and surfaces a clear HDR warning when subtitle burn-in may alter colorimetry.
- **Add Subtitles to Video — product integration lot.** The action is now finalized as a product surface: definitively registered in `ActionRegistry`, routed through the standard launcher/UI/CLI flow, listed in the active docs, and integrated into the Inno Setup packaging with its own video component, bundled `ffmpeg` / `ffprobe` dependencies, and an Explorer video context-menu entry labeled `Add subtitles to video`.

## 1.15.0

Released 2026-06-21.

- **Create Subtitle File (new AI actions).** Added `create-subtitles-audio` and `create-subtitles-video`, both visible separately in the installer and under Explorer with the label **Create Subtitle File**, but backed by one shared subtitle pipeline. Audio and video now converge to the same mono 16 kHz Whisper input; video adds only a discreet FFmpeg audio-extraction step before the common path. Output is an adjacent unique `.srt` with no overwrite.
- **Three Whisper models with DirectML GPU acceleration.** The subtitle pipeline ships with three selectable models through sherpa-onnx: **Whisper Base — Fast** (~280 MB), **Whisper Small — Recommended** (~925 MB, default), and **Whisper Large-v3 Turbo — Quality** (~3.1 GB). Each model is downloaded on demand, SHA256-pinned, and verified before use. The Turbo encoder uses ONNX external data format (graph file + separate weights file). The worker runs on GPU via DirectML with automatic CPU fallback (both init-level and inference-level); four native DML DLLs (sherpa-onnx 1.13.3 DML build, ORT 1.24.4 DirectML, DirectML 1.15.4) are bundled and SHA256-documented. A three-model radio picker (`CreateSubtitlesPickerForm`) lets the user choose before each run; headless selection via `--subtitles-model <id>`.
- **Worker isolation for Whisper.** Because FrameShift already ships a different ONNX Runtime stack for its existing AI features, Whisper inference now runs in a dedicated `FrameShift.SubtitlesWorker` process. This avoids native `onnxruntime.dll` collisions without changing the global ONNX runtime used by the rest of the app.
- **Long-media handling and cancellation.** Subtitle transcription now processes long media through overlapping windows under 30 seconds, merges duplicated boundary words, rebuilds readable SRT cues, and supports cancellation between windows with cleanup of temporary files and partial outputs.
- **Upscale Video optimization.** `upscale-video` now prefers an in-memory FFmpeg `rawvideo` pipeline instead of mandatory BMP frame extraction, while keeping the previous BMP pipeline as an automatic fallback. `UpscaleFrameProcessor` also reuses ONNX inputs and frame buffers to cut per-frame allocations and disk I/O without changing models, output naming, DirectML → CPU fallback, or encoding safety fallbacks.
- **AnimeVideo x2/x3 routing.** The visible `Real-ESRGAN AnimeVideo v3` option now auto-resolves to dedicated x2/x3 ONNX execution variants for anime requests at x2/x3, instead of always running the x4 graph and resizing back on CPU afterward. The picker, CLI surface and output naming stay unchanged.

## 1.14.0

Released 2026-06-21.

- **Version numbering change.** FrameShift now uses `1.<feature release>.<patch>`. Feature releases increment the middle number and start at patch `0`; small corrections then increment the final number (`1.14.1`, `1.14.2`, etc.). The previous public version was `1.0.13`.

- **Upscale Video (new AI action).** Added `upscale-video` with a DPI-aware model/scale picker, common batch progress, Explorer integration and installer component. Video frames use the FFmpeg runner and the same tiled ONNX core as Upscale Image; output preserves FPS and audio with NVENC → CPU and compatible-audio fallbacks. Cancellation removes partial output and temporary frames.
- Added video-tuned **Real-ESRGAN General v3** (default) and **Real-ESRGAN AnimeVideo v3** ONNX models to `Gaurox/frameshift-models/upscale-video-onnx/`. Both were exported from official weights, validated on CPU and DirectML, and pinned with real SHA256 checksums.
- Split hosted and local upscale artifacts by action: `upscale-image-onnx/` contains the three image models with its own README and Real-ESRGAN/Swin2SR licences; `upscale-video-onnx/` contains General v3, AnimeVideo v3 and a dedicated x4plus quality copy with its own README and BSD-3-Clause licence. Current builds use only these paths; the former `upscale-onnx/` URLs remain as legacy download compatibility for released versions, and valid local files are copied automatically into the new folders.
- Refactored per-frame image upscale work into `UpscaleFrameProcessor`; `upscale-image` retains its original three-model picker, x4plus default, naming and x2/x3/x4/custom behavior.
- Added distinct Upscale Image and Upscale Video icon assets for WinForms chrome and Explorer menus, plus the Upscale Video GIF/MP4 demonstration media used by the README.

## 1.0.13

- **Upscale Image — scale options.** The model picker now offers **x2 / x3 / x4** plus a **Custom size** mode with linked width/height fields (aspect locked to the source — editing one updates the other). Internally the model always runs at its native x4, then the result is resampled down (Lanczos) to the requested factor or size, so x2/x3 keep AI-grade detail. Everything is clamped to the model's reach (x1 … x4); a custom size larger than x4 is reduced to fit. Output naming reflects the choice (`_upscaled_2x`, `_upscaled_3x`, `_upscaled_4x`, or `_upscaled_<W>x<H>`). Headless flags: `--upscale-scale 2|3|4` and `--upscale-target <W>x<H>`. Custom size requires a single image; the presets apply to every selected file.

## 1.0.12

- **Upscale Image 4x (new AI action).** Added `upscale-image`, a local AI upscaler. Image → image x4, output PNG `_upscaled_4x` next to the source, downloaded on demand. Runs on GPU via DirectML with automatic CPU fallback; tiling is automatic and invisible (512 px tiles with overlap, adaptive 512→256→128 on out-of-memory). New module under `Core/AI/Upscale/`, optional installer component `ai\upscale_image`, Explorer entry `FrameShift AI → Upscale Image 4x`.
  - **Model picker.** A single Explorer entry opens a compact model picker (one exclusive choice per catalog model); `--upscale-model <id>` skips the picker for headless use. Three models, now hosted on `Gaurox/frameshift-models/upscale-image-onnx/` with pinned SHA256 (verified on download) and dedicated README + license texts:
    - **Real-ESRGAN x4plus** (default) — general photos/screenshots/AI images. BSD-3-Clause.
    - **Real-ESRGAN Anime 6B** — anime / illustration / line art. BSD-3-Clause.
    - **Swin2SR (Quality)** — restoration / anti-JPEG, highest fidelity, slower (transformer). Apache-2.0.
  - Auto-download is hard-blocked if a model's checksum is ever left as a placeholder. No third-party mirror URL is hardcoded. Swin2SR needs input multiple-of-8; the engine pads each tile and crops the result automatically.

## 1.0.11

- **Remove Background — model catalog.** The action now offers several selectable models, each with its own `--rmbg-model` value and Explorer context-menu entry. Free models are downloaded on demand; the BRIA modes are user-supplied:
  - **Fast** — BiRefNet Lite FP16, the default model. MIT license (free for commercial and non-commercial use). Runs on GPU via DirectML with automatic CPU fallback.
  - **High Resolution (Matting)** — BiRefNet HR. MIT license. **CPU only** (the model fails on GPU runtimes).
  - **High Resolution (General)** — BiRefNet HR. MIT license. **CPU only** (the model fails on GPU runtimes).
  - **BRIA Balanced** (~500 MB) and **BRIA High Quality** (~1 GB) — BRIA RMBG-2.0, licensed **CC BY-NC 4.0 (non-commercial use only)**. These models are user-supplied: they must be obtained manually from BRIA's official Hugging Face page, and FrameShift never downloads, bundles or redistributes them. Optional installer components are provided for them, unchecked by default.
- **Remove Background — queue.** Launching the action again while a progress window is already open now appends the new file to that window instead of opening a separate one. Each queued file keeps the options of its own launch (notably the chosen model), so successive launches with different models stay distinct in the queue.
- General UI improvements toward more consistent, DPI-aware window layouts.

## 1.0.10

- Added multi-file support for `Compress Video`, `Compress Audio`, and `Compress Image`: when several files are selected in Windows Explorer, the parallel instances are coalesced (mutex + named pipe + debounce) and a choice popup appears — **Use same settings for all files** opens one compression window and applies the result to the whole queue; **Configure each file separately** opens the compression window once per file in sequence, each file carrying its own settings; **Cancel** exits cleanly. Single-file behavior and headless CLI mode (`--profile`) are unchanged.
- Compress form headers now display the source filename (without path) in the subtitle line, making the current file immediately identifiable when configuring files one by one.
- Translated the `Media Info` action output to English for all three media kinds (video, audio, image): all section headers, field labels, units (`GiB`/`MiB`/`KiB`/`bytes`, `fps`, `channel(s)`), and compression values, plus the window labels (`File:`, `Information`, `Copy`, `Close`). No French text remains in the action.
- Added **LaMa 2025 (Fast)** as a second inpainting model in `Remove Object`: 93 MB, Apache-2.0, opencv/inpainting_lama Jan 2025 — identical API to LaMa FP32, smaller download, selectable from the ComboBox. Renamed existing model to **LaMa FP32 (Quality)**.
- Added `ForceCpu` per-model flag to `ObjectRemovalModelDefinition` to allow future models to opt into DirectML without engine changes.
- Added configurable AI models folder: user preferences are persisted in `%LOCALAPPDATA%\FrameShift\config\settings.json`; if `ModelsDirectory` is absent, empty, or not writable, the application automatically falls back to the default path (`%LOCALAPPDATA%\FrameShift\AI\Models`).
- Added "AI models folder" section to `MainForm` with Browse, Reset to default, and Open folder actions; the displayed path updates immediately on change.
- Added AI models folder choice to the Inno Setup installer: a dedicated page lets users pick a custom directory at install time; the choice is saved to `settings.json` and respected on uninstall.
- Fixed `Remove Background`: DirectML failures that occur during inference (`session.Run`) now trigger an automatic CPU retry instead of a hard crash; the progress bar shows a clean status message without internal ONNX Runtime build paths.
- Fixed AI error messages: `OnnxRuntimeException` details (including internal build paths such as `E:\_work\...`) are now written only to the diagnostic log; the UI displays a short, readable message.
- Centralized ONNX session creation (DirectML → CPU fallback) for `Remove Background`, `Remove Object`, and `RIFE Interpolate Video` into `OnnxProviderHelper`.

## 1.0.9

- Added `Remove Object (Image)` as a local AI inpainting action: visual editor with zoom/pan canvas, red-overlay brush mask, eraser, adjustable brush size, and fit-to-window; model catalogue with ComboBox selector (extensible for future models); LaMa FP32 as the default model (CPU-only — FFC/FFT operators unsupported by DirectML); on-demand model download with SHA-256 integrity check; output as `_cleaned.png` adjacent to the source; Explorer context-menu integration under `FrameShift AI → Remove object` for common image formats.

## 1.0.8

- Added `Remove Noise (Video)` as a local AI action with dedicated picker UI and adjacent output workflow.
- Expanded the shared AI model download flow so local AI actions use a consistent preflight/downloader UX.
- Standardized AI window and Explorer icons around the active assets in `Assets\Icons\ai`.
- Fixed AI engine lifecycle: `BackgroundRemovalEngine` and `RemoveNoiseEngine` are now created once per batch and reused across all files, then disposed at the end of the batch, eliminating the per-file ONNX session load cost.
- Fixed batch routing: replaced four redundant per-action wrapper methods with a single dispatch entry using a shared action-id registry, removing duplicate CLI paths for AI batch actions.
- Added unit tests for `FfmpegRunner.TryParseFfmpegTime`, `FfmpegProgressState` phase transitions, `ProgramCli.TryParseArguments`, and `ConversionActionHelper` error classification.

## 1.0.7

- Security and compliance fixes: completed third-party license notices, removed developer paths from scripts, added log rotation, added NuGet package lock files, added SECURITY.md.

## 1.0.6

- Added `Interpolate Video (RIFE)` as a local AI action with integrated model support, Explorer integration, and a dedicated picker UI.
- Added the shared RIFE model preflight/download flow so the model is validated before launch.
- Updated product and installer metadata to version `1.0.6`.

## 1.0.5

- Fixed `Audio Separation` DML fallback: on DirectML initialization failure the engine now falls back to the V1 CPU model (`htdemucs.onnx`) instead of running the split model on CPU, which had no benefit over the full in-graph model on that execution provider.
- Fixed `Audio Separation` ONNX session lifecycle: the engine is now created once per queue batch and reused across all files, eliminating the per-file load cost for large batches.
- Fixed `Audio Separation` picker radio buttons not rendering their selection circles on certain system themes; the engine radio buttons now use `BackColor = Surface` with visual-style rendering enabled so the indicator is always visible.
- Fixed layout overlap in the `Audio Separation` picker engine row that caused the GPU radio button circle to be painted over by the adjacent Automatic button's background.
- Added SHA256 integrity verification to `Remove Background` model download, consistent with the existing pattern in `Audio Separation`.
- Fixed `AppLogger` concurrent write safety: file append is now serialized across threads, preventing silent log line loss during parallel batch processing.
- Fixed `FfmpegRunner` cancellation: orphan processes are now force-killed on wait timeout, and the exit code is no longer accessed on a process that may still be running.
- Fixed installer FFmpeg/FFprobe source path to use the publish output folder instead of the source tree, ensuring the packaged binaries always match the built payload.
- Fixed installer context menu registry writes to target only HKLM on admin installs, eliminating duplicate Explorer entries.
- Fixed installer upgrade flow: the existing uninstaller now completes fully before the setup exits, preventing registry and file race conditions.
- Added `SHChangeNotify` call after installer registry writes so Explorer reflects context menu changes immediately without requiring a logoff.
- Hardened `build_installer.ps1` with a git cleanliness check, a changelog consistency gate, and an automated test run before packaging.
- Replaced the `MainForm` placeholder with a structured landing screen showing action categories and usage hint.
- Fixed `ProgressForm` GDI font leak: per-instance `Font` allocations replaced with shared static instances.

## 1.0.4

- Upgraded `Crop Image` with automatic border-aware crop suggestions, mouse-wheel zoom, fit-to-view, and drag navigation for faster visual adjustments.
- Brought the same interactive improvements to `Crop Video`, including frame-based auto crop that applies the selected rectangle to the full video.
- Tightened video crop normalization so even-dimension adjustments prefer trimming inward when needed, helping remove residual border pixels more cleanly.
- Refreshed the public README, site copy, and updated crop screenshots for the improved crop workflow.

## 1.0.3

- Added `Remove Noise (Audio)` picker UI with strength selection (Light / Normal / Strong / Maximum), optional stereo processing (two independent L+R passes), and 8-second audio preview.
- Added stereo processing pipeline to `Remove Noise` audio action: FFmpeg channel extraction via `pan` filter, two sequential DeepFilterNet3 passes, and FFmpeg stereo merge in the source container format.
- Updated `Remove Noise` audio action to respect the `noise-strength` option (previously always applied maximum denoising).

## 1.0.2

- Added `Remove Noise` as a local AI action for offline speech denoising via DeepFilterNet3, with adjacent unique output naming and Explorer context-menu integration.
- Simplified the `Remove Noise` experience to a direct action without profiles or extra UI settings.
- Updated the installer and release metadata to version `1.0.2`.

## 1.0.1

- Added `Audio Separation` as a local AI action with CPU and DirectML GPU paths, multi-stem export, and adjacent unique output naming.
- Added the `Audio Separation` picker UI and Explorer context-menu integration with a dedicated icon.
- Fixed CLI option routing for `--stems` and `--separate-engine` through the shared batch flow.
- Fixed `Audio Separation` progress reporting, model preflight selection, and installer packaging for the new action.

## 1.0.0

- Remove Background now uses the shared `ProgressForm`.
- Added a shared donation banner to `ProgressForm`.
- Updated shared-option batch UX for `Convert Video`, `Convert Audio`, `Convert Image`, and `Extract Audio`: the picker now opens first and the progress window appears only after explicit confirmation.
- Standardized action-window chrome so the title bar and taskbar icon now use the global FrameShift icon across action forms, while the internal function banner stays separate.
- Restructured the root Markdown documentation into a cleaner `docs/` hierarchy.
- Added a central documentation index in `docs/README.md`.
- Added and refreshed the active code file index in `docs/CODE_FILE_INDEX.md`.
- Added the video action `Extract Frames` with batch queue support, adjacent unique output folders, PNG export, cleanup on cancel/failure, and installer/context-menu integration.
- Added the audio action `Reverse Audio` with same-format output, FFprobe validation, clean cancellation, and adjacent unique naming.
- Added the audio action `Cut Audio` with single-file CLI/UI routing, same-format output, live time validation, clean cancellation, and installer/context-menu integration.
- Added the video action `Create GIF` with visual range selection, frame preview, looped GIF preview, GIF presets, adjacent unique naming, and installer/context-menu integration.
- Added the image action `Convert to Icon` with multi-size ICO generation, fit/fill and background options, dynamic previews, adjacent unique naming, and installer/context-menu integration.
- Fixed `Image to PDF` support alignment for WebP between launcher, UI flow and core validation.
- Fixed the installer component mapping so `Image to PDF` receives `ffmpeg.exe` when installed on its own.
- Merged Media Info probing into `FfprobeRunner` via a dedicated `TryProbeMediaInfoAsync(...)` path and removed the old direct-probe runner.
- Centralized the strictly equivalent `DeleteIfExists` cleanups on `ConversionActionHelper.DeleteIfExists(...)`.
- Made `build_installer.ps1` the canonical build script and turned `build_all.ps1` into a thin delegating wrapper.
- Corrected the documentation link that referenced `docs/CODE_FILE_INDEX.md`.

## Notes

- This changelog tracks notable project-level changes.
- Historical changes from legacy reference projects are intentionally excluded.
