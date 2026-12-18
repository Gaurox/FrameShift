using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using FrameShift.Core.Helpers;
using FrameShift.Core.Logging;

namespace FrameShift.Core.AI.RemoveBackground;

internal sealed class BriaDiffusionEngine(BackgroundRemovalModelDefinition model, AppLogger logger)
    : IBackgroundRemovalEngine
{
    private const string BasePipeline = "Fibo-2.0-edit-turbo";

    private static string WorkerDirectory => Path.Combine(AppContext.BaseDirectory, "Workers", "Bria3");
    internal static string SetupGuidePath => Path.Combine(WorkerDirectory, "INSTALL.txt");

    private static string PythonPath(string folder) => Path.Combine(folder, ".venv", "Scripts", "python.exe");

    internal static bool IsInstallationPresent(string folder, string modelName)
    {
        var transformer = Path.Combine(folder, modelName, "transformer");
        var pipeline = Path.Combine(folder, BasePipeline);
        return File.Exists(PythonPath(folder)) &&
            HasWeights(transformer) &&
            File.Exists(Path.Combine(pipeline, "model_index.json")) &&
            File.Exists(Path.Combine(pipeline, "fonts", "Aileron-Regular.otf")) &&
            File.Exists(Path.Combine(pipeline, "fonts", "DejaVuSans.ttf")) &&
            Directory.Exists(Path.Combine(pipeline, "processor")) &&
            File.Exists(Path.Combine(pipeline, "scheduler", "scheduler_config.json")) &&
            HasWeights(Path.Combine(pipeline, "text_encoder")) &&
            HasWeights(Path.Combine(pipeline, "vae"));
    }

    private static bool HasWeights(string directory)
    {
        try
        {
            return File.Exists(Path.Combine(directory, "config.json")) &&
                Directory.GetFiles(directory, "*.safetensors").Length > 0;
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }

    public async Task<string> RemoveBackgroundAsync(
        string inputPath, IProgress<InferenceProgress> progress, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var folder = ModelLocator.GetModelDirectory(model);
        var workerPath = Path.Combine(WorkerDirectory, "remove_background.py");
        if (!File.Exists(workerPath))
            throw new FileNotFoundException(L.Get("Bria3_WorkerMissing"), workerPath);

        using var output = OutputOperation.ForFile(OutputPathHelper.GetOutputPath(inputPath, "_nobg", ".png"));
        using var job = new BriaWorkerJob();
        var start = new ProcessStartInfo(PythonPath(folder))
        {
            WorkingDirectory = WorkerDirectory,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };
        foreach (var argument in new[]
        {
            "-I", "-B", "-u", "-X", "utf8", workerPath, job.Name,
            Path.Combine(folder, model.FileName), Path.Combine(folder, BasePipeline),
            Path.GetFullPath(inputPath), output.WorkingPath
        })
            start.ArgumentList.Add(argument);
        start.Environment["HF_HUB_OFFLINE"] = "1";
        start.Environment["TRANSFORMERS_OFFLINE"] = "1";
        start.Environment["HF_HUB_DISABLE_TELEMETRY"] = "1";

        progress.Report(new InferenceProgress(5, L.Get("Bria3_Loading")));
        logger.Log($"BRIA RMBG 3.0: processing {inputPath}.");
        cancellationToken.ThrowIfCancellationRequested();
        using var process = Process.Start(start) ?? throw new InvalidOperationException(L.Get("Bria3_WorkerMissing"));
        var stdin = process.StandardInput;
        var stdout = ReadWorkerProgressAsync(process.StandardOutput, stdin, progress, cancellationToken);
        var stderr = process.StandardError.ReadToEndAsync();
        try
        {
            await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            try
            {
                lock (stdin)
                    stdin.Close();
                job.Stop();
                await Task.WhenAll(process.WaitForExitAsync(), stdout, stderr)
                    .WaitAsync(TimeSpan.FromSeconds(10)).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                output.RetainForUnconfirmedProcess();
                logger.Log($"BRIA RMBG 3.0: could not confirm worker termination. {ex}");
                throw;
            }
            logger.Log("BRIA RMBG 3.0: worker stopped after cancellation.");
            cancellationToken.ThrowIfCancellationRequested();
        }

        await stdout.ConfigureAwait(false);
        var diagnostics = await stderr.ConfigureAwait(false);
        if (!string.IsNullOrWhiteSpace(diagnostics))
            logger.Log($"BRIA RMBG 3.0 worker: {diagnostics.Trim()}");
        cancellationToken.ThrowIfCancellationRequested();
        if (process.ExitCode != 0 || !File.Exists(output.WorkingPath))
        {
            logger.Log($"BRIA RMBG 3.0: output unavailable. Exit code {process.ExitCode}.");
            throw new InvalidOperationException(L.Get(process.ExitCode == 3
                ? "Bria3_CudaRequired"
                : "Bria3_WorkerFailed"));
        }

        var result = output.Publish(cancellationToken);
        OutputOperation.NotifySaved(() => progress.Report(new InferenceProgress(100, L.Get("BackgroundRemovalEngine_Done_7aa25384"))));
        OutputOperation.NotifySaved(() => logger.Log($"BRIA RMBG 3.0: saved {result}."));
        return result;
    }

    private async Task ReadWorkerProgressAsync(
        StreamReader reader, StreamWriter stdin, IProgress<InferenceProgress> progress,
        CancellationToken cancellationToken)
    {
        while (await reader.ReadLineAsync().ConfigureAwait(false) is { } line)
        {
            switch (line)
            {
                case "FRAMESHIFT_READY":
                    lock (stdin)
                        if (!cancellationToken.IsCancellationRequested)
                            stdin.WriteLine("start");
                    break;
                case "FRAMESHIFT_INFERENCE":
                    progress.Report(new InferenceProgress(50, L.Get("Bria3_Inference")));
                    break;
                case "FRAMESHIFT_SAVING":
                    progress.Report(new InferenceProgress(90, L.Get("BackgroundRemovalEngine_Saving_PNG_d1cfb92e")));
                    break;
                default:
                    logger.Log($"BRIA RMBG 3.0 worker: {line}");
                    break;
            }
        }
    }
}
