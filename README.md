# FrameShift

🌐 **English** | [简体中文](README.zh-CN.md) | [Español](README.es.md) | [Português (Brasil)](README.pt-BR.md) | [Русский](README.ru.md) | [Français](README.fr.md) | [日本語](README.ja.md) | [Bahasa Indonesia](README.id.md)

**1.24.0** adds [Balance volume](#balance-volume), primarily designed for watching
videos without constantly adjusting the volume between quiet dialogue and loud
scenes. It also adds **French, Japanese and Indonesian**, bringing the app,
installer and Explorer menus to **eight languages**, and simplifies translation
contributions through CSV files. The language chosen during an upgrade now applies
to application windows even when an older preference was saved.
See the [release notes](docs/RELEASE_NOTES_1.24.0.md) and
[qualification](docs/RELEASE_QUALIFICATION_1.24.0.md).

**[1.25.1 is available](https://github.com/Gaurox/FrameShift/releases/tag/v1.25.1)**
with the owner-accepted installer. **1.23.0** introduced **Find Loop** inside Cut
Video and fixes for hidden actions in the classic Explorer video menu.

**Special thanks to [zhazhayu01](https://github.com/zhazhayu01)** for the simplified
Chinese translation, Chinese README, and narrow-window layout fix for the search
field and action buttons. This release adapts
[their original contribution](https://github.com/zhazhayu01/FrameShift/commit/f078b0c3490ae43abba807bba24692df8ef446da)
into the multilingual application, installer and documentation.

## Current release — 1.25.1

1.25.1 fixes a potential yellow color shift in RIFE and AI video upscaling; 1.25.0 adds optional BRIA RMBG 3.0. The 1.24.1 changes improve trimming, timing, stream preservation and compatibility, with NVENC for qualified H.264 exports and experimental CUDA for General v3 ×4 and AnimeVideo v3 ×2 (off by default; DirectML then CPU fallback).

Create Subtitle File supports SRT, Advanced ASS (Classic, Word Highlight, Progressive Reveal) and FrameShift subtitle projects.

**Optional BRIA RMBG 3.0 requires manually obtaining RMBG 3.0 and Fibo 2.0 Edit Turbo from the official gated repositories and accepting their terms. Public weights are CC BY-NC 4.0, for non-commercial use only. Commercial use requires a separate BRIA agreement. FrameShift provides the adapter and setup guide; the user installs the weights and 64-bit Python 3.11/3.12 with NVIDIA CUDA/BF16. BRIA recommends 32 GB or more VRAM. Processing runs offline after setup.**

[BRIA RMBG 3.0](https://huggingface.co/briaai/RMBG-3.0) · [Fibo 2.0 Edit Turbo](https://huggingface.co/briaai/Fibo-2.0-edit-turbo) · [CC BY-NC 4.0](https://creativecommons.org/licenses/by-nc/4.0/) · [Setup](src/FrameShift/Workers/Bria3/INSTALL.txt) · [Changelog](docs/CHANGELOG.md) · [1.24.1](docs/RELEASE_NOTES_1.24.1.fr.md)

<p align="center">
  <strong>Free, open-source FFmpeg GUI for Windows — local media utility with Explorer right-click integration and local AI.</strong>
</p>

<p align="center">
  <a href="https://gaurox.dev/frameshift/"><img src="https://img.shields.io/badge/Website-gaurox.dev-4D79B4?style=flat-square" alt="Website" /></a>
  <a href="https://github.com/gaurox/FrameShift/releases"><img src="https://img.shields.io/github/v/release/gaurox/FrameShift?style=flat-square&label=Latest%20release&color=4D79B4" alt="Latest release" /></a>
  <a href="LICENSE"><img src="https://img.shields.io/badge/License-GPL%20v3-blue?style=flat-square" alt="License: GPL v3" /></a>
  <img src="https://img.shields.io/badge/Platform-Windows%2010%2F11-0078D4?style=flat-square&logo=windows" alt="Platform: Windows 10/11" />
  <img src="https://img.shields.io/badge/.NET-8%20LTS-512BD4?style=flat-square&logo=dotnet" alt=".NET 8 LTS" />
</p>

<p align="center">
  <img src="screenshots/Gif_demos/demo_menus_gif.gif" alt="FrameShift context menu workflow demo" width="900" />
</p>

---

## Table of Contents

- [Current release](#current-release--1251)

- [Download](#download)
- [Overview](#overview)
- [Why FrameShift](#why-frameshift)
- [Quick Workflow](#quick-workflow)
- [Balance volume](#balance-volume)
- [Languages and Translations](#languages-and-translations)
- [Actions](#actions)
- [Technology](#technology)
- [ImageSharp Licence — Maintainers and AI Agents](#imagesharp-licence--maintainers-and-ai-agents)
- [Documentation](#documentation)

---

## Download

**[→ Download latest release (.exe installer)](https://github.com/gaurox/FrameShift/releases/latest)**

Published version: **[1.25.1](https://github.com/Gaurox/FrameShift/releases/tag/v1.25.1)** · Windows 10 / 11 · self-contained · no extra install required.

The installer includes all eight languages and the features described below.

Versioning uses `1.<feature release>.<patch>`: feature releases start at `.0`; small fixes increment
the final number (`1.14.1`, `1.14.2`, etc.).

---

## Overview

FrameShift is a desktop utility for fast video, audio, image, and AI-assisted media tasks on Windows.  
Its main goal is simple: let you launch useful actions directly from Explorer context menus, make the right adjustments quickly, and save the result next to the source file with safe unique naming.

**Fixed in 1.21.1 — Remove Noise and window cleanup.** Denoise no longer leaves the audio/video settings window stuck on "Closing...". Required models are checked before Preview, and download cancellation and repeated close requests in Cut Video/Crop Image now finish correctly. See [the release notes](docs/RELEASE_NOTES_1.21.1.md).

**New in 1.21.0 — Extract Text.** Extract text from images and PDFs with local PP-OCRv6 Small or Tiny. Save UTF-8 text, structured JSON or a searchable PDF with its original appearance. PDF options include page ranges, native-text reuse, rendering quality and text layout. Reading order follows detected columns; oversized PDF pages automatically use a safe rendering resolution and report the adjustment. Models download on demand from the FrameShift Hugging Face repository with pinned revisions and SHA-256 checks: approximately **31.7 MB for Small** or **6.7 MB for Tiny**, including dictionaries and Apache-2.0 notices. Subsequent processing runs offline. See [the feature guide](docs/EXTRACT_TEXT.md) and [release notes](docs/RELEASE_NOTES_1.21.0.md).

**New in 1.20.1 — security and reliability fixes.** Hardened the installer, updated bundled image-processing and .NET components, and protected media outputs during filename collisions, cancellation and failure. See [the release notes](docs/RELEASE_NOTES_1.20.1.md) and [the qualification report](docs/RELEASE_QUALIFICATION_1.20.1.md).

**New in 1.20.0 — refreshed Windows interface.** Action dialogs and editors share consistent headers, spacing and buttons, adapt to the available screen space, and keep their main commands accessible. This release also brings improved keyboard navigation, readable queue/error details, and PerMonitorV2 DPI handling. Build evidence and the accepted qualification scope are recorded in [the release report](docs/RELEASE_QUALIFICATION_1.20.0.md).

**Join Videos, introduced in 1.19.0.** Arrange multiple clips on a lightweight visual timeline, then join them as one track. FrameShift uses direct concat only for a strict compatible stream signature; otherwise SDR clips normalize automatically to H.264/AAC MP4 with ratio-preserving padding and generated silence where needed. HDR mixing/normalization is refused in this first version.

Alongside the Explorer right-click menu, FrameShift opens a simple drop-driven window: drag in as many files as you want and it shows only the actions that fit them, grouped by type. Batch actions process compatible selected files with shared settings; interactive editors open one source, while combine actions merge multiple sources, so large batches are no longer limited by Explorer's multi-file context-menu cap.

Remove backgrounds, remove objects from images, upscale images and videos, remove noise, and separate audio locally with focused AI workflows launched directly from Explorer.
RIFE interpolation is also available as a dedicated local AI workflow for smoother motion on supported video clips.

<p align="center">
  <img src="screenshots/Gif_demos/demo_remove_bg_gif.gif" alt="FrameShift remove background demo" width="900" />
</p>

Upscale videos locally with Real-ESRGAN General v3, AnimeVideo v3, or x4plus Quality. FrameShift keeps
the source frame rate and audio, supports ×2 / ×3 / ×4 and custom sizes, and uses DirectML with CPU
and encoder fallbacks. Image and video upscale models remain isolated in their own verified folders.

<p align="center">
  <img src="screenshots/Gif_demos/demo_upscale_video.gif" alt="FrameShift Upscale Video original and x4 comparison" width="900" />
</p>

Upscale images with a local AI model picked from a simple dropdown: Real-ESRGAN x4plus for general photos, screenshots and AI images, Real-ESRGAN Anime 6B for illustrations and line art, and Swin2SR for restoration-grade quality. Choose ×2, ×3, ×4 or a custom target size (aspect-locked). It runs on the GPU via DirectML with CPU fallback, tiles large images automatically, and saves the result next to the source.

<p align="center">
  <img src="screenshots/AI_actions/Upscaler.png" alt="FrameShift upscale image model picker" width="900" />
</p>

Build image-based PDF documents with a visual layout workflow designed for quick adjustments.

<p align="center">
  <img src="screenshots/Gif_demos/Demo_image.to.pdf.gif" alt="FrameShift image to PDF demo" width="900" />
</p>

Crop images and videos with a dedicated visual editor that now supports automatic border detection, mouse-wheel zoom, and drag navigation for tighter framing with less manual work.

## Why FrameShift

- Right-click driven workflow for everyday media tasks
- Offline processing with local tools only
- No overwrite behavior, outputs stay next to source files
- FFmpeg and FFprobe at the core
- Focused WinForms interface built for speed and clarity
- Clean cancellation and practical batch-friendly flows

## Quick Workflow

1. Right-click a file in Explorer.
2. Choose a FrameShift action from the context menu.
3. Adjust only the settings you need.
4. Start processing and get a clean output beside the original file.

## Balance volume

**Balance volume** is primarily designed for watching films and other videos:
it reduces differences between quiet dialogue and loud action or music, helping
you avoid constantly reaching for the volume control. It also works on standalone
audio files and processes the whole mix, including every audio track.

- **Light**: gentle balancing that preserves more dynamics.
- **Moderate** (default): balanced everyday listening.
- **Strong / Night mode**: stronger balancing for listening at low volume.

Select the action in the main window or the audio/video Explorer menu. Processing
runs locally in **one FFmpeg pass**; only audio is re-encoded and **video is copied
without re-encoding**. Channel layouts, subtitles, chapters and metadata are
retained. The result is saved next to the original with a unique name.
See the [feature guide](docs/BALANCE_VOLUME.md) for formats and CLI options.

## Languages and Translations

The **1.24.0** application, subtitle worker, installer and Explorer captions support:

| Language | Code | README |
| --- | --- | --- |
| English | `en` | [English](README.md) |
| 简体中文 | `zh-CN` | [简体中文](README.zh-CN.md) |
| Español | `es` | [Español](README.es.md) |
| Português (Brasil) | `pt-BR` | [Português (Brasil)](README.pt-BR.md) |
| Русский | `ru` | [Русский](README.ru.md) |
| Français | `fr` | [Français](README.fr.md) |
| 日本語 | `ja` | [日本語](README.ja.md) |
| Bahasa Indonesia | `id` | [Bahasa Indonesia](README.id.md) |

The language selected during installation, upgrade or reinstall is applied to
application windows **on the next launch**, once per Windows user. This also
replaces an older saved language while preserving other preferences. Afterwards,
**Settings → Application language** lets you choose another language for the next
launch and updates installed Explorer menus. Windows may request administrator
authorization; machine-wide menu changes apply to all accounts.

Translation contributors can work in a spreadsheet without C#, Git or .NET: a
maintainer supplies a UTF-8 CSV containing the English source, context and target
text. Edit **Translation only**, keep variables and reference columns intact, and
return the file. Maintainers have offline export, validation, preview/import with
backups and change-review tools. Start with the [contributor guide](docs/TRANSLATING.md)
or the [maintenance workflow](docs/TRANSLATION_MAINTENANCE.md).

## Actions

### Video Actions

| Action | Short Description | Screenshot |
| --- | --- | --- |
| Convert Video | Convert video files to common formats with a fast, focused workflow. | <img src="screenshots/Video_actions/convert_video.png" alt="Convert Video" width="320" /> |
| Remove Audio | Create a silent video version without changing the basic workflow. | <img src="screenshots/Video_actions/convert_video.png" alt="Remove Audio" width="320" /> |
| Extract All Frames | Export every video frame as an image sequence. Explorer also offers commands for the first frame, last frame and keyframes. | <img src="screenshots/Video_actions/Create_gif.png" alt="Extract All Frames" width="320" /> |
| Create GIF | Turn a video segment into a GIF with preview-oriented controls. | <img src="screenshots/Video_actions/Create_gif.png" alt="Create GIF" width="320" /> |
| Join Videos | Arrange multiple clips on a visual timeline and join them into one track — direct concat when stream signatures match, automatic SDR H.264/AAC normalization otherwise. | <img src="screenshots/Video_actions/Join_videos.png" alt="Join Videos" width="320" /> |
| Add Subtitles to Video | Add a selectable subtitle track or burn subtitles into the video with a visual editor. | <img src="screenshots/Video_actions/Burn_subtitles.png" alt="Add Subtitles to Video" width="320" /> |
| Extract Audio | Pull the audio track from a video into a standalone file. | <img src="screenshots/Video_actions/Extract_audio.png" alt="Extract Audio" width="320" /> |
| Cut Video / Find Loop | Trim a video, find natural loops, preview the junction or create forward/backward loops. | <img src="screenshots/Video_actions/Cut_video.png" alt="Cut Video" width="320" /> |
| Crop Video | Remove unwanted borders or focus on a specific video area with visual controls, frame-based auto crop, zoom, and drag navigation. | <img src="screenshots/Video_actions/Crop_video.png" alt="Crop Video" width="320" /> |
| Rotate / Flip Video | Fix orientation issues or mirror video content quickly. | <img src="screenshots/Video_actions/rotate_video.png" alt="Rotate or Flip Video" width="320" /> |
| Resize Video | Change video dimensions for sharing, compatibility, or lighter exports. | <img src="screenshots/Video_actions/Resize_video.png" alt="Resize Video" width="320" /> |
| Compress Video | Reduce file size with practical quality-oriented presets. | <img src="screenshots/Video_actions/compress_video.png" alt="Compress Video" width="320" /> |
| Balance volume | Reduce quiet/loud differences while watching videos, with three intensities and no video re-encoding. | |
| Change Video Speed | Speed up or slow down a video with a simple adjustment flow. | <img src="screenshots/Video_actions/Change_video_speed.png" alt="Change Video Speed" width="320" /> |
| Interpolate Video | Generate smoother motion and higher frame-rate playback. | <img src="screenshots/Video_actions/Interpolate_video.png" alt="Interpolate Video" width="320" /> |
| Remove Noise (Video) | Remove background noise from a video's audio track without re-encoding the video. | <img src="screenshots/AI_actions/Remove_noise-video.png" alt="Remove Noise Video" width="320" /> |
| Media Info | Inspect technical media details directly from the FrameShift workflow. | <img src="screenshots/Video_actions/Media_info_video.png" alt="Media Info" width="320" /> |

### Audio Actions

| Action | Short Description | Screenshot |
| --- | --- | --- |
| Convert Audio | Convert audio files to other formats with a clean minimal flow. | <img src="screenshots/Audio_actions/convert_audio.png" alt="Convert Audio" width="320" /> |
| Cut Audio | Trim audio precisely without leaving the right-click workflow. | <img src="screenshots/Audio_actions/Cut_audio.png" alt="Cut Audio" width="320" /> |
| Reverse Audio | Reverse an audio file for sound design or quick experiments. | |
| Compress Audio | Reduce audio size for easier sharing and storage. | <img src="screenshots/Audio_actions/Compress_audio.png" alt="Compress Audio" width="320" /> |
| Balance volume | Apply the same whole-mix balancing to standalone audio files. | |
| Change Pitch | Shift audio pitch with a straightforward adjustment interface. | <img src="screenshots/Audio_actions/Change_pitch.png" alt="Change Pitch" width="320" /> |
| Change Audio Speed | Speed up or slow down audio while keeping the workflow simple. | <img src="screenshots/Audio_actions/Change_audio_speed.png" alt="Change Audio Speed" width="320" /> |
| Remove Noise (Audio) | Reduce background noise in audio with the local DeepFilterNet3 workflow. | <img src="screenshots/AI_actions/Remove_noise-audio.png" alt="Remove Noise Audio" width="320" /> |

### Image Actions

| Action | Short Description | Screenshot |
| --- | --- | --- |
| Convert Image | Convert images between practical everyday formats. | <img src="screenshots/Image_actions/Convert_Image.png" alt="Convert Image" width="320" /> |
| Compress Image | Reduce image size while keeping the process quick and readable. | <img src="screenshots/Image_actions/Compress_image.png" alt="Compress Image" width="320" /> |
| Convert to Icon | Build `.ico` files from images with multi-size export support. | <img src="screenshots/Image_actions/ConvertToIcon.png" alt="Convert to Icon" width="320" /> |
| Crop Image | Crop images visually with direct manipulation controls, auto crop, mouse-wheel zoom, and drag navigation. | <img src="screenshots/Image_actions/Crop_image.png" alt="Crop Image" width="320" /> |
| Resize Image | Resize images for web, sharing, or asset preparation. | <img src="screenshots/Image_actions/resize_image.png" alt="Resize Image" width="320" /> |
| Rotate / Flip Image | Correct image orientation or mirror an image in a few clicks. | <img src="screenshots/Image_actions/Rotate_image.png" alt="Rotate or Flip Image" width="320" /> |
| Image to PDF | Assemble one or more images into a PDF document. | <img src="screenshots/Image_actions/Image_to_pdf.png" alt="Image to PDF" width="320" /> |

### AI Actions

| Action | Short Description | Screenshot |
| --- | --- | --- |
| Extract Text | Extract text from PNG, JPEG, WebP, BMP and PDF with **PP-OCRv6 Small** or **Tiny**. Export TXT, JSON or a searchable PDF. Supports PDF page ranges, native text reuse, paragraph grouping, recognition rotation and CPU/DirectML. Models download on demand; subsequent processing is offline. | <img src="screenshots/AI_actions/Extract_text.png" alt="Extract Text model, output format and PDF page options" width="320" /> |
| Remove Background | Remove the background from an image with local AI modes: Fast, High Resolution Matting (CPU), High Resolution General (CPU), plus three optional **user-supplied** BRIA modes (RMBG 2.0 Balanced / High Quality and RMBG 3.0). The optional BRIA weights are supplied manually, under CC BY-NC 4.0; commercial use requires a separate BRIA agreement. See the [BRIA setup and licence information](THIRD_PARTY_NOTICES.md#bria-rmbg-30-and-fibo-20-edit-turbo--user-supplied). Re-launches while the progress window is already open are appended directly to the visible queue, including repeated runs on the same source file. | <img src="screenshots/Gif_demos/demo_remove_bg_gif.gif" alt="Remove Background" width="320" /> |
| Remove Noise (Audio) | Strip background noise from audio files with strength control, stereo mode, and live preview. | <img src="screenshots/AI_actions/Remove_noise-audio.png" alt="Remove Noise Audio" width="320" /> |
| Remove Noise (Video) | Denoise a video's audio track without re-encoding the video stream. | <img src="screenshots/AI_actions/Remove_noise-video.png" alt="Remove Noise Video" width="320" /> |
| Audio Separation | Split audio into vocals, drums, bass, other, and instrumental with the local AI workflow. | <img src="screenshots/AI_actions/Audio_separation.png" alt="Audio Separation" width="320" /> |
| Interpolate Video (RIFE) | Generate smoother motion with the local RIFE workflow, model preflight, and adjacent unique outputs. | <img src="screenshots/AI_actions/Interpolate_RIFE.png" alt="Interpolate Video RIFE" width="320" /> |
| Remove Object (Image) | Paint a mask over any object and let the local inpainting AI reconstruct the background. Two models available: LaMa FP32 (Quality) and LaMa 2025 (Fast). | <img src="screenshots/AI_actions/Remove_object.png" alt="Remove Object" width="320" /> |
| Upscale Image | Enlarge an image with a local AI model, chosen from a dropdown picker: **Real-ESRGAN x4plus** (general, default), **Real-ESRGAN Anime 6B** (anime / illustration), and **Swin2SR** (restoration / quality). Pick **×2 / ×3 / ×4** or a **custom target size** (aspect-locked width/height). Runs on GPU via DirectML with CPU fallback, automatic invisible tiling for large images, and the result saved as a new PNG next to the source. Models are downloaded on demand and integrity-checked. | <img src="screenshots/AI_actions/Upscaler.png" alt="Upscale Image" width="320" /> |
| Upscale Video | Enlarge a video **×2 / ×3 / ×4** (or to an aspect-locked target size) with **Real-ESRGAN General v3**, **AnimeVideo v3**, or x4plus Quality. Uses DirectML with CPU fallback and shared adaptive tiling; the default path now runs through a faster in-memory FFmpeg `rawvideo` pipeline, with the previous BMP workflow kept as fallback. For **AnimeVideo v3**, FrameShift now auto-selects dedicated x2/x3 execution variants internally instead of always running the x4 path then resizing on CPU. FPS and audio are preserved, encoding fallbacks stay safe, and batch progress/cancellation/adjacent unique output remain unchanged. Image and video models use separate hosted/local folders, each with dedicated documentation and licences; downloads are SHA256-verified. | <img src="screenshots/Gif_demos/demo_upscale_video.gif" alt="Upscale Video original and x4 comparison" width="320" /> |
| Create Subtitle File | Transcribe audio or video to a unique adjacent SRT, Advanced ASS or FrameShift subtitle customization project file using local Whisper AI. Three models available: **Whisper Base** (fast), **Whisper Small** (recommended, default), and **Whisper Large-v3 Turbo** (highest accuracy). Runs on GPU via DirectML with automatic CPU fallback. The Whisper engine runs in an isolated worker process to avoid ONNX Runtime conflicts with other AI actions. | |

## Built For

- Fast everyday media conversions
- Creator and editor utility workflows
- Clean Windows Explorer integration
- Offline processing environments
- Users who want practical tools instead of heavy software

## Technology

- C#
- .NET 8 LTS
- WinForms
- FFmpeg
- FFprobe
- Optional local AI components with ONNX Runtime DirectML/CPU, experimental CUDA for qualified video upscaling, and a user-installed Python/PyTorch CUDA environment for BRIA 3.0

## ImageSharp Licence — Maintainers and AI Agents

**Renewal reminder: the current Six Labors Community licence expires on 2028-01-01, according to its issuance email. Plan renewal in December 2027.**

FrameShift uses ImageSharp 4 for image processing. A valid private `sixlabors.lic` file is required for Release builds. Community keys expire and require periodic renewal; do not assume automatic renewal. See [Six Labors' confirmation](https://github.com/SixLabors/ImageSharp/discussions/3039) and [licence setup instructions](https://sixlabors.com/posts/licence-enforcement-changes/).

Before preparing any release, maintainers and AI agents must:

1. Check that the available licence is still valid. If it is expired or approaching expiry, ask the project owner to renew it through [Six Labors](https://licensing.sixlabors.com/).
2. Supply the private file through `SixLaborsLicenseFile` (for example, a process environment variable), or use a protected build secret as documented by Six Labors. Never commit the licence or its contents, print the key in logs, or include it in the installer.
3. Run the official release command, `build_installer.ps1`, with the licence configured. Do not bypass licence validation or downgrade to a vulnerable ImageSharp version to build a release.
4. After renewal, update the expiry date and renewal reminder in this section from the new issuance email.

The licence is checked during compilation. Installed FrameShift versions keep working after the key expires, and end users do not need their own key.

## Project Structure

```text
src/FrameShift/
installer/
docs/
tests/
```

## Documentation

- [Balance volume — Intensities, Formats and CLI](docs/BALANCE_VOLUME.md)
- [Release Notes 1.24.0](docs/RELEASE_NOTES_1.24.0.md)
- [Published 1.24.0 Announcement](docs/RELEASE_ANNOUNCEMENT_1.24.0.md)
- [Release Qualification 1.24.0](docs/RELEASE_QUALIFICATION_1.24.0.md)
- [Translation Contributor Guide](docs/TRANSLATING.md)
- [Translation Maintenance](docs/TRANSLATION_MAINTENANCE.md)
- [Extract Text — OCR, PDF Options and Model Downloads](docs/EXTRACT_TEXT.md)
- [Release Notes 1.23.0](docs/RELEASE_NOTES_1.23.0.md)
- [Release Qualification 1.23.0](docs/RELEASE_QUALIFICATION_1.23.0.md)
- [Release Notes 1.22.0](docs/RELEASE_NOTES_1.22.0.md)
- [Release Qualification 1.22.0](docs/RELEASE_QUALIFICATION_1.22.0.md)
- [Release Notes 1.21.1](docs/RELEASE_NOTES_1.21.1.md)
- [Release Qualification 1.21.1](docs/RELEASE_QUALIFICATION_1.21.1.md)
- [Release Notes 1.21.0](docs/RELEASE_NOTES_1.21.0.md)
- [Release Qualification 1.21.0](docs/RELEASE_QUALIFICATION_1.21.0.md)
- [Documentation Index](docs/README.md)
- [Project Overview](docs/PRODUCT_GUIDE.md)
- [Project Rules](docs/PROJECT_RULES.md)
- [Architecture Freeze](docs/ARCHITECTURE_FREEZE.md)
- [Migration Plan](docs/MIGRATION_PLAN.md)
- [Changelog](docs/CHANGELOG.md)
- [Release Notes 1.18.1](docs/RELEASE_NOTES_1.18.1.md)
- [Release Notes 1.20.0](docs/RELEASE_NOTES_1.20.0.md)
- [Release Notes 1.20.1](docs/RELEASE_NOTES_1.20.1.md)
- [Installed Release Tests](docs/UI_PHASE_G_MANUAL_TESTS.md)
- [Release Notes 1.19.0](docs/RELEASE_NOTES_1.19.0.md)
- [Release Checklist and Versioning](docs/RELEASE_CHECKLIST.md)
- [Dark / Light Theme Implementation](docs/DARK_LIGHT_THEME_IMPLEMENTATION.md)
- [Shared UI Contract](docs/UI_FOUNDATION.md)
- [UI Visual Standard](docs/UI_STANDARDIZATION.md)
- [Developing a New Window](docs/UI_WINDOW_DEVELOPMENT_GUIDE.md)
- [Code File Index](docs/CODE_FILE_INDEX.md)
- [UI/DPI Development Plan](docs/UI_AUDIT_AND_STANDARDIZATION_PLAN_2026-09-28.md)
- [UI Phase D1 — Manual Tests](docs/UI_PHASE_D1_MANUAL_TESTS.md)
- [UI Phase D2 — Manual Tests](docs/UI_PHASE_D2_MANUAL_TESTS.md)
- [UI Phase D3 — Manual Tests](docs/UI_PHASE_D3_MANUAL_TESTS.md)
- [UI Phase E — Manual Editor Tests](docs/UI_PHASE_E_MANUAL_TESTS.md)
- [RIFE Interpolation Notes](docs/RIFE_INTERPOLATION_NOTES.md)
- [Upscale Video Implementation](docs/UPSCALE_VIDEO_PLAN.md)
- [Third-Party Model Licences](THIRD_PARTY_NOTICES.md)

## FAQ

**Is FrameShift free?**  
Yes. Completely free, no subscription, no trial period.

**Is it open source?**  
Yes. GNU GPL v3.0. Source code is available in this repository.

**Does it send my files anywhere?**  
No. All processing happens locally on your machine. No upload, no cloud, no telemetry.

**Does it require FFmpeg to be installed separately?**  
No. FFmpeg and FFprobe are bundled — nothing to install manually.

**Does it work without an internet connection?**  
Yes. FrameShift is fully offline. An internet connection is needed for initial optional model downloads and BRIA 3.0 manual environment/model setup. Subsequent inference runs offline.

**What Windows versions are supported?**  
Windows 10 and Windows 11 (x64).

**Is it a replacement for HandBrake or Shutter Encoder?**  
It is an alternative for quick, everyday media tasks from the Windows right-click menu. HandBrake and Shutter Encoder are more complete converters; FrameShift is faster to reach (no app to open) and adds local AI features like background removal, upscaling, stem separation and denoising.

---

## Notes

- FrameShift is distributed under the GNU GPL v3.0. See [LICENSE](LICENSE).
- Third-party components and optional AI model notices are listed in [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).
- `references/` is reference-only.
- Active runtime resources must stay inside the real FrameShift project tree.
- The only official release command is:

```powershell
 .\build_installer.ps1
```

It validates the release inputs and version entry, restores locked dependencies, runs mandatory Release tests, clears only `publish\FrameShift-win-x64\`, publishes the self-contained `win-x64` payload, validates its required files, then compiles Inno Setup. Any required failure returns a non-zero exit code. `build_all.ps1`, `build_publish.ps1`, and `build_publish.bat` are compatibility wrappers to this command.

---

## Related / Keywords

FFmpeg GUI · FFmpeg frontend · FFmpeg interface · free video converter Windows · batch media converter · Windows right-click media tools · HandBrake alternative · Shutter Encoder alternative · Format Factory alternative · local AI media tools · remove background offline Windows · RIFE GUI · RIFE interpolation Windows · Demucs GUI · audio stem splitter free · DeepFilterNet GUI · noise removal audio Windows · image upscaler Windows · Real-ESRGAN GUI · LaMa inpainting Windows · offline AI tools Windows · privacy-friendly media converter
