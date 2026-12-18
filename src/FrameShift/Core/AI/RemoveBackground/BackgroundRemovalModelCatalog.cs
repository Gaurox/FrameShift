using System;
using System.Collections.Generic;
using System.Linq;

namespace FrameShift.Core.AI.RemoveBackground;

internal static class BackgroundRemovalModelCatalog
{
    private static readonly BackgroundRemovalModelDefinition[] s_models =
    [
        new(
            "fast",
            L.Get("BackgroundRemovalModelCatalog_BiRefNet_Lite_FP16_Fast_c93919b8"),
            "birefnet_lite-onnx",
            "model_fp16.onnx",
            "https://huggingface.co/Gaurox/frameshift-models/resolve/main/birefnet_lite-onnx/model_fp16.onnx",
            "D39B897CEB16AE654C1731F3DBA0CF9B368D9CAE74B5A57459B455CC8BFEC402",
            114_538_221L,
            L.Get("BackgroundRemovalModelCatalog_MIT_License_Free_for_commercial_and__594b40f6"),
            1024),
        new(
            "high-resolution",
            L.Get("BackgroundRemovalModelCatalog_BiRefNet_HR_Matting_High_Resolution__2e91288f"),
            "birefnet_hr-matting-onnx",
            "BiRefNet_HR-matting-epoch_135.onnx",
            "https://huggingface.co/Gaurox/frameshift-models/resolve/main/birefnet_hr-matting-onnx/BiRefNet_HR-matting-epoch_135.onnx",
            "45B7D92CE0E2E75E1C8A564A9E84C87AC9DA7F4315D2DEEEF3674864E809AEF3",
            1_098_928_867L,
            L.Get("BackgroundRemovalModelCatalog_MIT_License_Official_BiRefNet_upstre_3b1c1d55"),
            2048,
            ForceCpu: true),
        new(
            "high-resolution-general",
            L.Get("BackgroundRemovalModelCatalog_BiRefNet_HR_General_High_Resolution__4c2776ec"),
            "birefnet_hr-general-onnx",
            "BiRefNet_HR-general-epoch_130.onnx",
            "https://huggingface.co/Gaurox/frameshift-models/resolve/main/birefnet_hr-general-onnx/BiRefNet_HR-general-epoch_130.onnx",
            "DB0217E99B25E0C4F6F4DCA2892FF1F7EA7ABA38FB6AD84F93122A4024BE536A",
            1_098_928_953L,
            L.Get("BackgroundRemovalModelCatalog_MIT_License_Official_BiRefNet_upstre_3b1c1d55"),
            2048,
            ForceCpu: true),
        // BRIA RMBG-2.0 — user-supplied, NOT distributed by FrameShift.
        // The model is gated and licensed CC BY-NC 4.0 (non-commercial). The user must
        // obtain the ONNX file manually from the official BRIA page (see InfoPageUrl).
        // DownloadUrl is intentionally empty: FrameShift never downloads or mirrors it.
        // SHA256 values are the content hashes of the official onnx/model_fp16.onnx and
        // onnx/model.onnx files (briaai/RMBG-2.0), each cross-checked against the exact
        // official byte size (513,576,499 / 1,024,331,469). Verified 2026-06-03. Note: the
        // HF tree API lfs.oid is NOT the content SHA256 for these Xet-backed files.
        new(
            "bria-balanced",
            L.Get("BackgroundRemovalModelCatalog_Remove_Background_BRIA_Balanced_68a7d55d"),
            @"RemoveBackground\BriaBalanced",
            "model_fp16.onnx",
            "",
            "9DC47DB40D113090BA5D7A13D8FCFD9EE4EDA510CE92613219B2FE19DA4746F6",
            513_576_499L,
            L.Get("BackgroundRemovalModelCatalog_BRIA_RMBG_2_0_CC_BY_NC_4_0_non_comme_02b70e96"),
            1024,
            ManualOnly: true,
            InfoPageUrl: "https://huggingface.co/briaai/RMBG-2.0/tree/main",
            ModeLabel: L.Get("BackgroundRemovalModelCatalog_BRIA_Balanced_cd099601"),
            OutputIsAlpha: true),
        new(
            "bria-high-quality",
            L.Get("BackgroundRemovalModelCatalog_Remove_Background_BRIA_High_Quality_a49c905d"),
            @"RemoveBackground\BriaHighQuality",
            "model.onnx",
            "",
            "5B486F08200F513F460DA46DD701DB5FBB47D79B4BE4B708A19444BCD4E79958",
            1_024_331_469L,
            L.Get("BackgroundRemovalModelCatalog_BRIA_RMBG_2_0_CC_BY_NC_4_0_non_comme_02b70e96"),
            1024,
            ManualOnly: true,
            InfoPageUrl: "https://huggingface.co/briaai/RMBG-2.0/tree/main",
            ModeLabel: L.Get("BackgroundRemovalModelCatalog_BRIA_High_Quality_e039058e"),
            OutputIsAlpha: true),
        new(
            "bria-3",
            L.Get("ExplorerMenu_remove_background_bria_3"),
            @"RemoveBackground\Bria3",
            "RMBG-3.0",
            "",
            "",
            0,
            L.Get("Bria3_License"),
            0,
            ManualOnly: true,
            InfoPageUrl: "https://huggingface.co/briaai/RMBG-3.0",
            ModeLabel: "BRIA 3.0",
            UsesBriaDiffusion: true)
    ];

    public static IReadOnlyList<BackgroundRemovalModelDefinition> GetAll() => s_models;

    public static BackgroundRemovalModelDefinition GetDefault() =>
        GetById("fast") ?? s_models[0];

    public static BackgroundRemovalModelDefinition? GetById(string? modelId)
    {
        if (string.IsNullOrWhiteSpace(modelId))
        {
            return null;
        }

        return s_models.FirstOrDefault(model =>
            string.Equals(model.Id, modelId, StringComparison.OrdinalIgnoreCase));
    }
}
