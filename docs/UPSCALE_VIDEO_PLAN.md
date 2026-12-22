# Upscale Video — Implementation Reference

Status: **implemented in FrameShift 1.14.0**, optimized in **1.15.0**.

The [NVIDIA research notes](NVIDIA_ACCELERATION_RESEARCH.md#cuda-pour-les-actions-ia)
link the Upscale Video CUDA pilot to the FFmpeg and RIFE investigations.

## User flow

- Action: `upscale-video`
- Explorer: `FrameShift AI → Upscale Video 4x`
- Picker: model + x2 / x3 / x4 or custom aspect-locked size
- Output: adjacent, unique, original container
- CLI:

```text
FrameShift.exe --action upscale-video --upscale-model <id> --upscale-scale 2|3|4 <video>
```

## Models

Hosted in `Gaurox/frameshift-models/upscale-video-onnx/`:

| ID | Model | SHA256 |
|---|---|---|
| `realesr-general-x4v3` | Real-ESRGAN General v3 (default) | `DBB0561758E0727C76B7BF6B539A988D3B3050D51F01DCF60C842DE6E6ADD349` |
| `realesr-animevideov3` | Real-ESRGAN AnimeVideo v3 | `6CB9454787F6B0948CB1C25BE0C7DA797AD83EC2696FC005CA4C967217B9CD77` |
| `realesr-animevideov3-x2` | Real-ESRGAN AnimeVideo v3 (FrameShift x2 execution variant) | `B3C1B93492C7BE8CA2C7B2EEADCA311BF1ADC709C296AA3AD14ABFA7890E4A44` |
| `realesr-animevideov3-x3` | Real-ESRGAN AnimeVideo v3 (FrameShift x3 execution variant) | `D3268B927AD1AEA8DBE24790CB6044714FFE3CA7D70C3A1D204063CDBA994B92` |
| `realesrgan-x4plus-video` | Real-ESRGAN x4plus Quality | `37651C96722D0156AAEE27404F31FBB62E93B4AB4AB9E9DB07DA2200500232AC` |

All five use BSD-3-Clause. The HF folder contains its own README and licence.

Image models remain isolated in `upscale-image-onnx/`. The former `upscale-onnx/` path is retained
only for compatibility with FrameShift 1.0.12/1.0.13. Valid local legacy files are copied into the
new action-specific folders.

## Architecture

- Shared with Upscale Image: catalogue, SHA256 downloader, ONNX frame processor, adaptive tiling,
  x4 native inference and Lanczos resizing.
- Video-specific: `UpscaleVideoAction`, `UpscaleVideoSettings`, `VideoUpscaleEngine`, picker and batch
  definition.
- Anime-specific optimization: one visible `AnimeVideo v3` picker entry, but x2/x3 requests are
  auto-routed to dedicated ONNX execution variants so the old CPU-side downscale step is skipped.
- ONNX: DirectML first, CPU fallback; one session reused for all frames, with reusable inputs/buffers in `UpscaleFrameProcessor`.
- FFmpeg: default in-memory `rawvideo` decode → process → encode path; BMP extraction/reconstruction retained as automatic fallback.
- Encoding: NVENC → CPU fallback; incompatible audio is transcoded.
- Cancellation: FFmpeg termination, partial-output deletion and temporary-directory cleanup.

## Experimental CUDA

Use the **Use CUDA (experimental)** checkbox for **General v3 ×4** or
**AnimeVideo v3 ×2**. The checkbox starts unchecked. DirectML remains the
default, followed by CPU if DirectML fails.

```text
FrameShift.exe --action upscale-video --upscale-device cuda <video>
FrameShift.exe --action upscale-video --upscale-model realesr-animevideov3 --upscale-scale 2 --upscale-device cuda <video>
```

The optional provider is loaded offline. Extract
`runtimes/win-x64/native/onnxruntime_providers_cuda.dll` from the
[Microsoft.ML.OnnxRuntime.Gpu.Windows 1.24.4 package](https://www.nuget.org/packages/Microsoft.ML.OnnxRuntime.Gpu.Windows/1.24.4)
to `Tools\cuda\onnxruntime_providers_cuda.dll` next to `FrameShift.exe`.
Provide the NVIDIA Windows x64 CUDA 12 and cuDNN 9 runtime libraries on the
application's PATH. The regular installer continues to ship the DirectML
runtime. An unavailable or mismatched CUDA provider falls back to DirectML,
then CPU if needed. During inference, FrameShift retries the current frame on
the next provider after recoverable device failures and reuses that session
for subsequent frames. The first CUDA inference with an empty driver cache
can take around 50 seconds on the tested system.

## Assets

- `Assets/Icons/ai/upscale_video.ico`
- `Assets/Icons/ai/upscale_video.png`
- `screenshots/Gif_demos/demo_upscale_video.gif`
- `screenshots/Video_demos/demo_upscale_video.mp4`

## Validation baseline

- paths with spaces and accents;
- source FPS, duration and audio preserved;
- x2 / x3 / x4 and unique naming;
- DirectML and CPU fallback;
- cancellation and temporary cleanup;
- MP4, MKV, WebM and AVI;
- multi-file batch and Explorer picker.
- optimized path validated on the default `rawvideo` pipeline, with automatic fallback kept for compatibility.

## CUDA pilot (2026-11-18)

The pilot used a GeForce RTX 5090 (driver 617.42), the catalogue-verified
`realesr-animevideov3-x2` model and the existing rawvideo pipeline with the same
NVENC settings for both providers. FrameShift's DirectML build of ONNX Runtime
1.24.4 successfully registered the CUDA DLL from the Windows GPU package of the
same version. CUDA 12 and cuDNN 9 libraries were supplied locally for the test.

| Source and frame count | Output | DirectML | CUDA, warm cache | Time saved |
|---|---|---:|---:|---:|
| 640×360, 48 frames | 1280×720 | 1.53 s | 1.32 s | 14% |
| 1280×720, 36 frames | 2560×1440 | 3.52 s | 2.87 s | 18% |

Times are end-to-end medians of two warmed trials per provider. The first CUDA
run with an empty cache took **49.29 s** for the 48-frame clip, compared with
**1.69 s** for DirectML in the same process. After restarting with the populated
cache, the first CUDA run took **1.74 s** for that clip and **2.79 s** for the
720p clip. Both providers produced the expected dimensions and frame counts.
Pairwise PSNR between the encoded outputs was approximately 56 dB.

The prototype exercised fallback after a missing CUDA dependency and after a
real inference allocation failure with the CUDA memory limit set to 8 MiB.
Following the inference failure, both FFmpeg processes stopped, the partial
output was removed, and a fresh DirectML attempt completed both clips.

The tested provider was
`runtimes/win-x64/native/onnxruntime_providers_cuda.dll` from the
[Microsoft.ML.OnnxRuntime.Gpu.Windows 1.24.4 package](https://www.nuget.org/packages/Microsoft.ML.OnnxRuntime.Gpu.Windows/1.24.4).
Its SHA-256 was `CE1C698CAE708FD4ED9AB36EDDF256213DF40779D0806D20F32132C5D422DA72`.
Local harness and raw measurements are under `scratch/cuda-ai-pilot/`.

Release qualification still needs coverage of long clips and first-inference
cancellation before automatic selection is considered. The experimental
choice is limited to the two combinations measured here.

### General v3 ×4 follow-up

The follow-up used the catalogue-verified default General v3 model, the same
RTX 5090 and ONNX Runtime 1.24.4 combination, and identical NVENC settings for
both providers. A new process and an empty CUDA cache were used for each
resolution. The warm figures are medians of three exports.

| Source → output | First DirectML | Empty CUDA cache | Warm DirectML | Warm CUDA |
|---|---:|---:|---:|---:|
| 640×360 → 2560×1440, 48 frames | 3.61 s | 52.36 s | 2.83 s | 2.64 s |
| 960×540 → 3840×2160, 36 frames | 4.36 s | 52.14 s | 4.25 s | 3.43 s |

After restarting with a populated CUDA cache, the first 1440p export took
2.92 s on DirectML and 3.08 s on CUDA. The first 4K export took 4.29 s and 3.86 s
respectively. Both providers produced the requested dimensions and frame
counts. Pairwise PSNR was 57.92 dB for 1440p and 53.34 dB for 4K.

DirectML finished both exports after a missing CUDA DLL and after a real
CUDA inference allocation failure. The prototype stopped its FFmpeg
processes and removed the partial output before restarting on DirectML.
Raw measurements and the local harness are under `scratch/cuda-general-v3/`.

## 1.25.1 color correction

The shared AI video timeline preserves supported SDR source matrix, range and metadata in the output, correcting a possible yellow shift in RIFE and Upscale Video. Supported HDR/wide-gamut inputs follow the existing SDR normalization policy. See [changelog](CHANGELOG.md) and [1.24.1 correction inventory](RELEASE_NOTES_1.24.1.fr.md).
