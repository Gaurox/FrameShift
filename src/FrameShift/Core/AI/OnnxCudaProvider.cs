using System.Security.Cryptography;
using FrameShift.Core.Logging;
using Microsoft.ML.OnnxRuntime;

namespace FrameShift.Core.AI;

internal static class OnnxCudaProvider
{
    private const string ProviderLibrary = "onnxruntime_providers_cuda.dll";
    private const string ProviderHash = "CE1C698CAE708FD4ED9AB36EDDF256213DF40779D0806D20F32132C5D422DA72";
    private static readonly Lazy<OrtEpDevice?> Device = new(RegisterDevice);

    internal static InferenceSession? TryCreateSession(string modelPath)
    {
        try
        {
            if (Device.Value is not { } device) return null;
            using var options = new SessionOptions { GraphOptimizationLevel = GraphOptimizationLevel.ORT_ENABLE_ALL };
            options.AppendExecutionProvider(OrtEnv.Instance(), [device], new Dictionary<string, string>());
            return new InferenceSession(modelPath, options);
        }
        catch (Exception ex) when (ex is OnnxRuntimeException or IOException or UnauthorizedAccessException
            or DllNotFoundException or EntryPointNotFoundException or BadImageFormatException)
        {
            AppLogger.LogStatic($"CUDA: session unavailable. Using DirectML/CPU. {ex.Message}");
            return null;
        }
    }

    private static OrtEpDevice? RegisterDevice()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Tools", "cuda", ProviderLibrary);
        if (!File.Exists(path))
        {
            AppLogger.LogStatic("CUDA: optional provider DLL missing. Using DirectML/CPU.");
            return null;
        }

        using var file = File.OpenRead(path);
        if (Convert.ToHexString(SHA256.HashData(file)) != ProviderHash)
        {
            AppLogger.LogStatic("CUDA: optional provider DLL failed SHA-256 verification. Using DirectML/CPU.");
            return null;
        }

        var env = OrtEnv.Instance();
        env.RegisterExecutionProviderLibrary("FrameShiftCuda", path);
        var device = env.GetEpDevices().FirstOrDefault(candidate =>
            candidate.EpName == "CUDAExecutionProvider" && candidate.HardwareDevice.VendorId == 0x10de);
        if (device is null)
            AppLogger.LogStatic("CUDA: NVIDIA execution device unavailable. Using DirectML/CPU.");
        return device;
    }
}
