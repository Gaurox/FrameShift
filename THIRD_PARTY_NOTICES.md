# Third-Party Notices

This project is licensed under the GNU General Public License v3.0.  
See [LICENSE](LICENSE) for the full project license text.

Third-party components keep their own licenses. The main project license does not replace or rewrite those upstream licenses.

Every release carries this document as `licenses/THIRD_PARTY_NOTICES.md`. The
same directory contains the FrameShift GPLv3 text (`licenses/LICENSE`) and the
additional native-worker and OCR license texts identified below.

---

## FFmpeg and FFprobe

FrameShift bundles `ffmpeg.exe` and `ffprobe.exe` as part of its installer and local toolchain.

- Build: [`2026-10-29-git-31ba826726-essentials_build-www.gyan.dev`](https://github.com/GyanD/codexffmpeg/releases/tag/2026-10-29-git-31ba826726) by Gyan Doshi (Windows x64 static essentials build, 29 October 2026).
- Vendor archive: [`ffmpeg-2026-10-29-git-31ba826726-essentials_build.7z`](https://www.gyan.dev/ffmpeg/builds/packages/ffmpeg-2026-10-29-git-31ba826726-essentials_build.7z), SHA-256 `94C9D4EAE0817F4C2CC8C78FE2D001DB347CE4A433A52F1D9312FF6A886451F8`.
- Upstream project: [FFmpeg](https://ffmpeg.org/download.html), source commit [`31ba826726fd0d1547f2c22e041848d1d7f3f860`](https://github.com/FFmpeg/FFmpeg/commit/31ba826726fd0d1547f2c22e041848d1d7f3f860).
- This revision includes the fixes for [MP4 encryption metadata stack exhaustion](https://github.com/FFmpeg/FFmpeg/commit/969c7eb091989a664cb7bf66a1f02051cc46cb52) and [uninitialized HDR10+ metadata bytes](https://github.com/FFmpeg/FFmpeg/commit/2c2f6e96e31795ae95a8f8323a493ffbc493111f).
- Bundled binary SHA-256: `ffmpeg.exe` `557E97AF30A1C9B6DFBD08A1D2A04894279DD15A77D23B1723E560CC7F4FC90E`; `ffprobe.exe` `11CB2352BAC147BB8906F567AF9AF1DA3779ECA73E7A71A49A81C7D277E289CD`.
- The repository stores these two unmodified executables in `src/FrameShift/Tools/ffmpeg/ffmpeg-tools.zip` (SHA-256 `AD1A117ECE468DC5888FD735C6421AA5B80E954353C88FBAD01BC970E98AF524`); it is extracted offline during build and is not included in the installer.
- Configuration verified from bundled FFmpeg: static GPLv3 build with `--enable-gpl --enable-version3`, including FrameShift-required codecs/libraries such as libx264, libx265, libvpx, libopus, libmp3lame, libwebp and libass.
- License: **GNU General Public License v3.0 or later** (build compiled with `--enable-gpl --enable-version3`)
- Source code: https://ffmpeg.org/download.html

This build includes components licensed under LGPL and GPL. Because this build was compiled with `--enable-gpl`, the binary as a whole is governed by the GPL v3+. FrameShift is itself distributed under GPL v3, which is compatible with this requirement.

In compliance with the GPL, users who wish to obtain the corresponding source code for the bundled FFmpeg build may refer to the upstream source repository listed above, or to the build provider (www.gyan.dev).

---

## .NET Runtime and System.Security.Cryptography.Pkcs

The self-contained `win-x64` publish includes the .NET 8 Windows Desktop runtime.

- Source: https://github.com/dotnet/runtime and https://github.com/dotnet/wpf
- License: **MIT License**
- Build SDK: Microsoft .NET **8.0.427**; self-contained .NET/Windows Desktop runtime: **8.0.33** (application and subtitle worker).
- Explicit NuGet dependency: **System.Security.Cryptography.Pkcs 8.0.2**, overriding PDFsharp's older transitive requirement.
- Release notes: [.NET 8.0.33](https://github.com/dotnet/core/blob/main/release-notes/8.0/8.0.33/8.0.33.md).
- PKCS package copyright: Microsoft Corporation. The self-contained runtime's licence and third-party notices are included in its payload.

The classic x64 Explorer video-menu component is compiled from C# with Native
AOT **8.0.33** (SDK 8.0.427). It incorporates .NET runtime code under its upstream
licenses. The exact compiler-package `LICENSE.TXT` and `THIRD-PARTY-NOTICES.TXT`
are distributed as `licenses/shell-native/LICENSE.txt` and
`licenses/shell-native/THIRD-PARTY-NOTICES.txt`. Its content-addressed native DLL
and build/probe provenance are identified by `Shell/<SHA-256>/component.json`.

---

## NAudio

- NuGet package: `NAudio` version 2.2.1
- Source: https://github.com/naudio/NAudio
- License: **MIT License**
- Copyright: Copyright © Mark Heath and Contributors

---

## PDFsharp

- NuGet package: `PDFsharp` version 6.2.4
- Source: https://github.com/empira/PDFsharp
- License: **MIT License**
- Copyright: Copyright © empira Software GmbH

---

## Extract Text: PDFium, YamlDotNet, Clipper2 and GlyphLessFont

- `PDFiumCore` 156.0.8076: .NET bindings from [PDFiumCore](https://github.com/Dtronix/PDFiumCore), **Apache-2.0**; full text in `licenses/ocr/PDFium-LICENSE.txt`.
- Native `pdfium.dll`: Chromium/PDFium build 8076 supplied through PDFiumCore's `bblanchon.PDFium.Win32` dependency. PDFium is **BSD-3-Clause**, with separately licensed components. The complete native release licence directory is preserved in `licenses/ocr/pdfium-native/`, including its top-level `LICENSE` and notices for FreeType, ICU, libpng, libjpeg, OpenJPEG, LCMS, Abseil and the remaining bundled components. Upstream source: [PDFium](https://pdfium.googlesource.com/pdfium/), binary release: [pdfium-binaries chromium/8076](https://github.com/bblanchon/pdfium-binaries/releases/tag/chromium%2F8076).
- `YamlDotNet` 18.1.0: [upstream](https://github.com/aaubry/YamlDotNet), **MIT**, full text in `licenses/ocr/YamlDotNet-LICENSE.txt`.
- `Clipper2` 2.0.0: [upstream](https://github.com/AngusJohnson/Clipper2), **Boost Software License 1.0**, full text in `licenses/ocr/Clipper2-LICENSE.txt`.
- Tesseract's `GlyphLessFont`: **Apache-2.0**, copyright 2020 Google Inc., author Zdenko Podobny. The unchanged font is embedded for invisible searchable-PDF text. Source revision and SHA-256 are recorded in `licenses/ocr/GlyphLessFont-NOTICE.txt`; the licence is in `licenses/ocr/APACHE-2.0.txt`. [Source](https://github.com/tesseract-ocr/tesseract/blob/db20f322d03664d1e878e2fbf6e904f5da755594/src/api/pdf_ttf.h). Tesseract's recognition engine is not bundled.

The canonical packaging script verifies the presence of every OCR notice and the required managed/native OCR binaries before compiling the installer.

---

## PP-OCRv6 Models

The optional Extract Text feature downloads complete **PP-OCRv6 Tiny** or **PP-OCRv6 Small** ONNX packages from [Gaurox/frameshift-models](https://huggingface.co/Gaurox/frameshift-models/tree/b4f8fa610edff25e059959fb478bd3879e26f7a7), pinned at revision `b4f8fa610edff25e059959fb478bd3879e26f7a7`.

- Folders: `pp-ocrv6-tiny-onnx/` and `pp-ocrv6-small-onnx/`.
- Official originals: [Tiny detector](https://huggingface.co/PaddlePaddle/PP-OCRv6_tiny_det_onnx), [Tiny recognizer](https://huggingface.co/PaddlePaddle/PP-OCRv6_tiny_rec_onnx), [Small detector](https://huggingface.co/PaddlePaddle/PP-OCRv6_small_det_onnx), [Small recognizer](https://huggingface.co/PaddlePaddle/PP-OCRv6_small_rec_onnx).
- License: **Apache-2.0**, as declared by the official model repositories. Each download preserves the full `LICENSE`, `NOTICE-export-provenance.md`, official component model cards, configurations, character dictionary, source manifest and checksums.
- Weight files are unchanged official ONNX exports; no Python or Paddle runtime is bundled. Weights are downloaded on demand, excluded from the installer and stored under the configured local models directory. FrameShift verifies all package files against its embedded size/SHA-256 manifest.

---

## SixLabors.ImageSharp

- NuGet package: `SixLabors.ImageSharp` version 4.1.2
- Source: https://github.com/SixLabors/ImageSharp
- License: **Six Labors Split License**
  - Apache 2.0 when the qualifying criteria in the upstream license are met, including open-source or source-available software.
  - Six Labors Commercial License for other scenarios.
- FrameShift is distributed under GPL v3 (an OSI-approved open-source license), so the Apache 2.0 branch of the Split License applies.

Full license text: https://github.com/SixLabors/ImageSharp/blob/v4.1.2/LICENSE

Version 4 requires a valid Six Labors build licence for Release compilation. Open-source projects can apply at https://licensing.sixlabors.com/. The vendor permits Debug compilation with a licence warning; FrameShift does not suppress or bypass licence validation.

---

## ONNX Runtime DirectML

- NuGet package: `Microsoft.ML.OnnxRuntime.DirectML` version 1.24.4
- Source: https://github.com/microsoft/onnxruntime
- License: **MIT License**
- Copyright: Copyright © Microsoft Corporation

---

## Remove Background Models

FrameShift's optional `Remove Background` feature downloads one of the following models at runtime:

### BiRefNet Lite FP16 (Fast)

- Model: `BiRefNet Lite FP16`
- Source URL used by the application:
  `https://huggingface.co/Gaurox/frameshift-models/resolve/main/birefnet_lite-onnx/model_fp16.onnx`
- Upstream model repository: https://huggingface.co/onnx-community/BiRefNet_lite-ONNX
- License: **MIT License**

### BiRefNet HR Matting (High Resolution)

- Model: `BiRefNet_HR-matting-epoch_135.onnx`
- Source URL used by the application:
  `https://huggingface.co/Gaurox/frameshift-models/resolve/main/birefnet_hr-matting-onnx/BiRefNet_HR-matting-epoch_135.onnx`
- Upstream model card: https://huggingface.co/ZhengPeng7/BiRefNet_HR-matting
- Upstream repository and release source: https://github.com/ZhengPeng7/BiRefNet
- License: **MIT License**
- Runtime note in FrameShift `1.0.11`: this mode is currently executed on **CPU only**

### BiRefNet HR General (High Resolution)

- Model: `BiRefNet_HR-general-epoch_130.onnx`
- Source URL used by the application:
  `https://huggingface.co/Gaurox/frameshift-models/resolve/main/birefnet_hr-general-onnx/BiRefNet_HR-general-epoch_130.onnx`
- Upstream model card: https://huggingface.co/ZhengPeng7/BiRefNet_HR
- Upstream repository and release source: https://github.com/ZhengPeng7/BiRefNet
- License: **MIT License**
- Runtime note in FrameShift `1.0.11`: this mode is currently executed on **CPU only**

These models are not stored in the repository and are downloaded on demand into the local user profile.

### BRIA RMBG-2.0 (BRIA Balanced / BRIA High Quality) — user-supplied

- Models: `model_fp16.onnx` (~500 MB, "BRIA Balanced") and `model.onnx` (~1 GB, "BRIA High Quality")
- Official source the user must visit: https://huggingface.co/briaai/RMBG-2.0/tree/main
- License: **BRIA RMBG-2.0 — CC BY-NC 4.0 (non-commercial use only)**
- **FrameShift does NOT distribute, bundle, mirror, host or download these models.** They are
  user-supplied: the user must obtain the file manually from BRIA's official page above, review
  BRIA's documentation and licensing, and place it in the corresponding local model folder.
- FrameShift verifies the file against the official BRIA file's content SHA256, cross-checked
  against the exact official byte size (verified 2026-06-03). On mismatch FrameShift directs the
  user back to the official BRIA page rather than redistributing anything.
- BRIA support is optional, off by default, and intended for non-commercial use only.
  No commercial compatibility is claimed.

### BRIA RMBG 3.0 and Fibo 2.0 Edit Turbo — user-supplied

- Provider: BRIA AI. Official gated repositories: [RMBG-3.0](https://huggingface.co/briaai/RMBG-3.0) and [Fibo-2.0-edit-turbo](https://huggingface.co/briaai/Fibo-2.0-edit-turbo).
- Both model cards specify [CC BY-NC 4.0](https://creativecommons.org/licenses/by-nc/4.0/) for public weights. Commercial use requires a separate BRIA agreement. Retain the upstream licence, attribution and notices for all downloaded components.
- Official access forms also require a declaration of intended use and acceptance of BRIA's privacy policy and terms; academic access is restricted to non-commercial research and teaching and is subject to request. See [BRIA terms and policies](https://bria.ai/legal-lobby). A commercial agreement may impose additional obligations; the existing offline adapter has no commercial-contract qualification or attribution agent.
- FrameShift supplies its own optional adapter and setup instructions. The user manually installs Python, PyTorch, Diffusers and the models, authenticates with Hugging Face and accepts the conditions for both repositories. FrameShift does not bundle, download, mirror or redistribute the weights.
- The worker uses local files, safetensors and `trust_remote_code=False`. Preflight checks installation completeness; it does not verify a pinned SHA-256 for these manually installed weights.
- Requires 64-bit Python 3.11/3.12 and NVIDIA CUDA/BF16; BRIA recommends 32 GB or more VRAM. No CPU/DirectML fallback for this mode.
- The model licence is distinct from the FrameShift GPLv3 code licence. FrameShift grants no commercial rights to BRIA weights and implies no BRIA endorsement. For commercial work obtain a separate agreement with BRIA or use an appropriately licensed model.
- [Manual setup](src/FrameShift/Workers/Bria3/INSTALL.txt) and [technical licence review](docs/BRIA_3_LICENSE_REVIEW.md).

---

## Remove Noise Model

FrameShift's optional `Remove Noise` feature downloads the following model at runtime:

- Model: `DeepFilterNet3 ONNX` (enc, erb_dec, df_dec, config)
- Source URL used by the application:
  `https://huggingface.co/Gaurox/frameshift-models/resolve/main/deepfilternet3_onnx/`
- Upstream project: https://github.com/Rikorose/DeepFilterNet
- License: **MIT or Apache 2.0** (dual-licensed upstream)

This model is not stored in the repository and is downloaded on demand into the local user profile.

---

## Audio Separation Models

FrameShift's optional `Audio Separation` feature downloads the following models at runtime:

- CPU model: `HTDemucs V1` (`htdemucs.onnx`)
- GPU model: `HTDemucs V2 Split` (`htdemucs_split.onnx`)
- Source URL used by the application:
  `https://huggingface.co/Gaurox/frameshift-models/resolve/main/htdemucs/`
- Upstream project: https://github.com/facebookresearch/demucs
- License: **MIT License**

These models are not stored in the repository and are downloaded on demand into the local user profile.

---

## Video Interpolation Models (RIFE)

FrameShift's optional `Interpolate Video (RIFE)` feature downloads the following models at runtime:

- Model: `RIFE v4.25 Lite` (`rife_v425_lite.onnx`)
- Model: `RIFE v4.26 x2` (`rife_v426_x2.onnx`)
- Source URL used by the application:
  `https://huggingface.co/Gaurox/frameshift-models/resolve/main/rife/`
- Upstream project: https://github.com/hzwer/ECCV2022-RIFE
- License: **MIT License**

These models are not stored in the repository and are downloaded on demand into the local user profile.

---

## Remove Object Models

FrameShift's optional `Remove Object` feature downloads one of the following models at runtime (user choice via ComboBox).

> **Common data notice**: Both models below are based on LaMa weights trained on the Places2 dataset (MIT CSAIL).
> Places2 terms restrict use to *"non-commercial research and educational purposes only"*.
> The commercial status of weights derived from Places2 data is not formally settled.
> FrameShift is a free, donation-supported application and documents this honestly.

### LaMa FP32 (Quality)

- Model: `LaMa FP32 (Quality)` (`lama_fp32.onnx`, ~208 MB)
- Source URL:
  `https://huggingface.co/Gaurox/frameshift-models/resolve/main/lama-onnx/lama_fp32.onnx`
- ONNX port: [Carve/LaMa-ONNX](https://huggingface.co/Carve/LaMa-ONNX) — **Apache-2.0**
- Original model: [advimman/lama](https://github.com/advimman/lama) — **Apache-2.0**, Copyright © 2021 Samsung Research
- **Weights**: trained on Places2 — commercial use not guaranteed (see notice above)

### LaMa 2025 (Fast)

- Model: `LaMa 2025 (Fast)` (`inpainting_lama_2025jan.onnx`, ~93 MB)
- Source URL:
  `https://huggingface.co/Gaurox/frameshift-models/resolve/main/lama-opencv-onnx/inpainting_lama_2025jan.onnx`
- ONNX optimization: [opencv/inpainting_lama](https://huggingface.co/opencv/inpainting_lama) — **Apache-2.0**, January 2025
- Original model: [advimman/lama](https://github.com/advimman/lama) — **Apache-2.0**, Copyright © 2021 Samsung Research
- **Weights**: trained on Places2 — commercial use not guaranteed (see notice above)

These models are not stored in the repository and are downloaded on demand into the local user profile.

---

## Upscale Image and Video Models

FrameShift's optional `Upscale Image` and `Upscale Video` features download models at runtime. Image
models are hosted under `upscale-image-onnx/`; video models are hosted separately under
`upscale-video-onnx/`. Each directory contains its own README, checksums, provenance and applicable
license texts. The former `upscale-onnx/` folder is retained only for old-release URL compatibility;
current FrameShift builds do not reference it. No model is bundled in the installer or source repository.

### Real-ESRGAN General v3 (video default)

- Model: `realesr_general_x4v3.onnx` (4,867,430 bytes, FP32)
- Exported from the official `realesr-general-x4v3.pth` weights (SRVGGNetCompact, 32 convolution blocks).
- SHA256: `DBB0561758E0727C76B7BF6B539A988D3B3050D51F01DCF60C842DE6E6ADD349`
- Upstream: https://github.com/xinntao/Real-ESRGAN — **BSD-3-Clause**, Copyright © 2021 Xintao Wang

### Real-ESRGAN AnimeVideo v3

- Model: `realesr_animevideov3.onnx` (2,493,430 bytes, FP32)
- Exported from the official `realesr-animevideov3.pth` weights (SRVGGNetCompact, 16 convolution blocks).
- SHA256: `6CB9454787F6B0948CB1C25BE0C7DA797AD83EC2696FC005CA4C967217B9CD77`
- Upstream: https://github.com/xinntao/Real-ESRGAN — **BSD-3-Clause**, Copyright © 2021 Xintao Wang

### Real-ESRGAN AnimeVideo v3 — FrameShift x2/x3 execution variants

- Models: `realesr_animevideov3_x2.onnx` and `realesr_animevideov3_x3.onnx` (2,493,683 bytes each, FP32)
- Derived from the same official `realesr-animevideov3.pth` ONNX export by appending a final in-graph
  x0.5 / x0.75 linear resize, so FrameShift can keep one visible AnimeVideo v3 option while avoiding
  the previous CPU-side downscale step for anime x2/x3 requests.
- SHA256 x2: `B3C1B93492C7BE8CA2C7B2EEADCA311BF1ADC709C296AA3AD14ABFA7890E4A44`
- SHA256 x3: `D3268B927AD1AEA8DBE24790CB6044714FFE3CA7D70C3A1D204063CDBA994B92`
- Upstream: https://github.com/xinntao/Real-ESRGAN — **BSD-3-Clause**, Copyright © 2021 Xintao Wang

### Real-ESRGAN x4plus (image default; video quality option)

- Model: `realesrgan_x4plus_fp16.onnx` (~34 MB, FP16 weights with float32 I/O)
- Hosted as byte-identical copies in both action-specific folders; each copy has the same pinned SHA256.
- Upstream project: https://github.com/xinntao/Real-ESRGAN — **BSD-3-Clause**, Copyright © 2021 Xintao Wang
- License: **BSD-3-Clause** (covers the model weights, not just the code)

### Real-ESRGAN x4plus anime 6B (anime / illustration)

- Model: `realesrgan_x4plus_anime_6b.onnx` (~18 MB, FP32)
- Exported to ONNX from the official `RealESRGAN_x4plus_anime_6B.pth` weights (RRDBNet, 6 blocks).
- Upstream project: https://github.com/xinntao/Real-ESRGAN — **BSD-3-Clause**, Copyright © 2021 Xintao Wang
- License: **BSD-3-Clause**

### Swin2SR real-world x4 (restoration / quality)

- Model: `swin2sr_realworld_x4.onnx` (~54 MB, FP32 transformer)
- Upstream project: https://github.com/mv-lab/swin2sr — base model
  https://huggingface.co/caidas/swin2SR-realworld-sr-x4-64-bsrgan-psnr
- ONNX from https://huggingface.co/onnx-community/swin2SR-realworld-sr-x4-64-bsrgan-psnr-ONNX
- License: **Apache-2.0**

These models are not stored in the repository and are downloaded on demand into the local user profile.

---

---

## Create Subtitle File — sherpa-onnx

FrameShift's optional `Create Subtitle File` feature uses the sherpa-onnx library for local Whisper inference.

### sherpa-onnx NuGet package

- NuGet package: `org.k2fsa.sherpa.onnx` version 1.13.3
- Source: https://github.com/k2-fsa/sherpa-onnx
- License: **Apache License 2.0**
- Copyright: Copyright 2022-2025 Next-gen kaldi authors

### sherpa-onnx-c-api.dll (bundled native DLL, DirectML build)

The worker process bundles a custom build of `sherpa-onnx-c-api.dll` compiled from sherpa-onnx 1.13.3
source with `-DSHERPA_ONNX_ENABLE_DIRECTML=ON` to enable GPU acceleration on Windows.

- Source: https://github.com/k2-fsa/sherpa-onnx (tag v1.13.3)
- License: **Apache License 2.0**
- SHA-256: `BD41BDD1EE47766B11DB2D84174637F6725C8C0894004AF9880176BB93F2B0D8`
- Full notice: `src/FrameShift.SubtitlesWorker/native-dml/THIRD_PARTY_NOTICES.txt`

### onnxruntime.dll + onnxruntime_providers_shared.dll (bundled native DLLs, DirectML build)

The worker process bundles the ORT 1.24.4 DirectML binaries directly (rather than via the NuGet
package already used by the main app) to keep the two ORT stacks isolated.

- Source: Microsoft.ML.OnnxRuntime.DirectML 1.24.4 (win-x64)
- License: **MIT License** — Copyright © Microsoft Corporation
- SHA-256 (onnxruntime.dll): `E7EEDEC6A6F26DC39DC948276A75EF6D2BEE3FFF944D874CEED0BBD3B97BFF40`
- SHA-256 (onnxruntime_providers_shared.dll): `265C8DAF29637CB259CAC8BE9F08F2CD45F3883F0F0E4949CBFDDD5B4CBEC3B6`
- Full notice: `src/FrameShift.SubtitlesWorker/native-dml/THIRD_PARTY_NOTICES.txt`

### DirectML.dll (bundled native DLL)

- Source: Microsoft.AI.DirectML 1.15.4 (bin/x64-win)
- License: **Microsoft DirectML License**
- SHA-256: `9C9E6D822561C6C41B90E6994B3E8857CF1D66DBFB1E0C4C799C7C89B4E92DA1`
- Native-worker notices and the exact DirectML package terms are distributed in
  `licenses/subtitles-worker-native/`:
  `THIRD_PARTY_NOTICES.txt`, `DirectML-LICENSE.txt`, and
  `DirectML-THIRD_PARTY_NOTICES.txt`. The Apache 2.0 text for the custom
  sherpa-onnx native build is distributed there as `APACHE-2.0.txt`.

---

## Create Subtitle File — Whisper Models

FrameShift's optional `Create Subtitle File` feature downloads OpenAI Whisper ONNX models at runtime.

- Models: Whisper Base, Whisper Small, Whisper Large-v3 Turbo (ONNX exports, FP32)
- Hosted at: `https://huggingface.co/Gaurox/frameshift-models/` (subfolders `whisper-base-onnx/`,
  `whisper-small-onnx/`, `whisper-large-v3-turbo-onnx/`)
- Upstream project: https://github.com/openai/whisper
- License: **MIT License** — Copyright © 2022 OpenAI
- ONNX export toolchain: sherpa-onnx export scripts (Apache 2.0)

These models are not stored in the repository and are downloaded on demand into the local user profile.

---

## Recommendation

If public redistribution requirements change upstream, keep the corresponding license texts and attribution notes in this file or in a dedicated `licenses/` folder.
