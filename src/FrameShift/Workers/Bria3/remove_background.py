"""FrameShift adapter for BRIA's local RMBG 3.0 Diffusers pipeline."""

import ctypes
import json
import sys
from ctypes import wintypes
from pathlib import Path


PROMPT = json.dumps({
    "edit_instruction": (
        "Generate a detailed grayscale alpha matte. Map the opaque foreground to white and the "
        "background to black. Produce soft, anti-aliased grayscale gradients at the edges of the "
        "subject to represent fine details and transparency."
    )
})


def join_job(name: str) -> None:
    kernel = ctypes.WinDLL("kernel32", use_last_error=True)
    kernel.OpenJobObjectW.argtypes = [wintypes.DWORD, wintypes.BOOL, wintypes.LPCWSTR]
    kernel.OpenJobObjectW.restype = wintypes.HANDLE
    kernel.GetCurrentProcess.restype = wintypes.HANDLE
    kernel.AssignProcessToJobObject.argtypes = [wintypes.HANDLE, wintypes.HANDLE]
    kernel.AssignProcessToJobObject.restype = wintypes.BOOL
    kernel.CloseHandle.argtypes = [wintypes.HANDLE]

    job = kernel.OpenJobObjectW(0x0001, False, name)  # JOB_OBJECT_ASSIGN_PROCESS
    if not job:
        raise ctypes.WinError(ctypes.get_last_error())
    try:
        if not kernel.AssignProcessToJobObject(job, kernel.GetCurrentProcess()):
            raise ctypes.WinError(ctypes.get_last_error())
    finally:
        kernel.CloseHandle(job)


def main(model: Path, base: Path, input_path: Path, output_path: Path) -> int:
    import torch
    from diffusers import BriaFibo2Pipeline, BriaFibo2Transformer2DModel
    from PIL import Image, ImageChops, ImageOps

    if not torch.cuda.is_available() or not torch.cuda.is_bf16_supported():
        print("PyTorch requires a CUDA GPU with BF16 support.", file=sys.stderr)
        return 3

    properties = torch.cuda.get_device_properties(0)
    print(f"CUDA: {properties.name}, {properties.total_memory // (1024 ** 2)} MiB VRAM")

    Image.MAX_IMAGE_PIXELS = 80_000_000
    with Image.open(input_path) as loaded:
        if loaded.width * loaded.height > Image.MAX_IMAGE_PIXELS:
            raise ValueError("Image exceeds the 80 megapixel limit.")
        original = ImageOps.exif_transpose(loaded).convert("RGBA")
    source = Image.new("RGB", original.size, "white")
    source.paste(original, mask=original.getchannel("A"))

    with torch.inference_mode():
        transformer = BriaFibo2Transformer2DModel.from_pretrained(
            str(model / "transformer"), dtype=torch.bfloat16, local_files_only=True,
            use_safetensors=True, trust_remote_code=False,
        )
        pipeline = BriaFibo2Pipeline.from_pretrained(
            str(base), transformer=transformer, dtype=torch.bfloat16, local_files_only=True,
            use_safetensors=True, trust_remote_code=False,
        ).to("cuda")
        pipeline.set_progress_bar_config(disable=True)
        fonts = [str(base / "fonts" / name) for name in ("Aileron-Regular.otf", "DejaVuSans.ttf")]
        print("FRAMESHIFT_INFERENCE")
        result = pipeline(
            prompt=PROMPT, image=source, num_inference_steps=4, guidance_scale=1.0,
            generator=torch.Generator("cuda").manual_seed(0), fonts=fonts,
        ).images[0]

    print("FRAMESHIFT_SAVING")
    matte = result.convert("L").resize(original.size, Image.Resampling.LANCZOS)
    original.putalpha(ImageChops.multiply(matte, original.getchannel("A")))
    original.save(output_path, format="PNG", compress_level=1)
    return 0


if __name__ == "__main__":
    join_job(sys.argv[1])
    print("FRAMESHIFT_READY")
    if sys.stdin.readline().strip() == "start":
        sys.exit(main(*(Path(argument) for argument in sys.argv[2:])))
