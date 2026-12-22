# RIFE Interpolation Notes

## Status

`Interpolate Video (RIFE)` is part of the active FrameShift surface in version `1.0.6`.

The [NVIDIA research notes](NVIDIA_ACCELERATION_RESEARCH.md)
record the CUDA and TensorRT benchmarks and the conditions for resuming the pilot.

## Scope

This action is the local AI interpolation path:

- action id: `interpolate-video-rife`
- category: AI / video
- model behavior: `x2` native, `x4` built as chained `x2` passes
- launch mode: UI-first picker with preflight before processing
- output rule: adjacent file with unique naming
- runtime rule: local model only, no cloud dependency
- frame sizing: input frames are padded to the next multiple of `64`, then cropped back after inference

## Related active files

- `src/FrameShift/Core/Actions/RifeInterpolateVideoAction.cs`
- `src/FrameShift/Core/Actions/RifeInterpolateVideoSettings.cs`
- `src/FrameShift/Core/AI/VideoInterpolation/RifeFrameInterpolationEngine.cs`
- `src/FrameShift/Core/AI/VideoInterpolation/RifeModelCatalog.cs`
- `src/FrameShift/Core/AI/VideoInterpolation/RifeModelDefinition.cs`
- `src/FrameShift/Core/AI/VideoInterpolation/RifeModelDownloader.cs`
- `src/FrameShift/Core/AI/VideoInterpolation/RifeModelLocator.cs`
- `src/FrameShift/Windows/AI/RifeInterpolateVideoPickerForm.cs`
- `tests/FrameShift.Tests/RifeInterpolateVideoSettingsTests.cs`

## Packaging notes

- version metadata must stay aligned on `1.0.6`
- `installer/FrameShift.iss` must keep the `ai\\interpolate_video_rife` component and menu wiring
- release payload remains `self-contained win-x64`

## 1.25.1 color correction

The shared AI video timeline preserves supported SDR source matrix, range and metadata in the output, correcting a possible yellow shift in RIFE and Upscale Video. Supported HDR/wide-gamut inputs follow the existing SDR normalization policy. See [changelog](CHANGELOG.md) and [1.24.1 correction inventory](RELEASE_NOTES_1.24.1.fr.md).
