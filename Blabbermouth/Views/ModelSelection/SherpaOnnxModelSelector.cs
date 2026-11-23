using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Threading;
using Blabbermouth.Core;
using Blabbermouth.Data;
using Blabbermouth.Data.Speech;
using Blabbermouth.Windows;

namespace Blabbermouth.Views.ModelSelection;

public sealed class SherpaOnnxModelSelector : ModelSelector
{
    private const SttKind Kind = SttKind.SherpaOnnx;

    public SherpaOnnxModelSelector()
    {
        Configure(
            header: "Select Model",
            customPathHint: "...or bring your own sherpa-onnx model",
            linkText: "(Models can be found here, only \"streaming\" models work)",
            linkUri: new("https://github.com/k2-fsa/sherpa-onnx/releases/tag/asr-models"));
        ModelSelect.ItemsSource = Models.Keys;
        ModelSelect.SelectedIndex = Models.Count > 0 ? 0 : -1;
    }

    protected override async Task ContinueClicked()
    {
        if (!string.IsNullOrWhiteSpace(CustomModelPathValue))
        {
            SttManager.Model = new("N/A", CustomModelPathValue, "N/A");
            SttManager.Kind = Kind;
            SttManager.ResetRecognizers();

            Settings.LastModel = CustomModelPathValue;
            Settings.LastModelWasCustom = true;

            MainWindow.FinishDialog();
            return;
        }

        if (SelectedModelName is not { } selectedModel) return;

        DownloadableModel model = Models[selectedModel];

        if (!model.IsPresent)
        {
            DownloadProgressBar.Value = 0;
            StartDownload();
            DownloadCts = new CancellationTokenSource();
            try
            {
                await model.DownloadAndExtractAsync(progress =>
                    { Dispatcher.UIThread.Post(() => { DownloadProgressBar.Value = progress * 100; }); },
                    DownloadCts.Token);
            }
            catch (OperationCanceledException)
            {
                EndDownload();
                return;
            }
            catch (Exception ex)
            {
                await MainWindow.ShowErrorAsync(
                    $"Failed to download and extract the model:\n{ex}",
                    "Error");
                EndDownload();
                return;
            }
            finally
            {
                DownloadCts.Dispose();
                DownloadCts = null;
            }
            EndDownload();
        }

        SttManager.Model = new("N/A", model.DirectoryPath, "N/A");
        SttManager.Kind = Kind;
        SttManager.ResetRecognizers();

        Settings.LastModel = selectedModel;
        Settings.LastModelWasCustom = false;

        MainWindow.FinishDialog();
    }

    #region Model download links
    public override Dictionary<string, DownloadableModel> Models => new()
    {
        ["English Large (nemo-parakeet-unified-en-0.6b-int8-streaming-1120ms"] = new("sherpa-onnx-nemo-parakeet-unified-en-0.6b-int8-streaming-1120ms",
            "https://github.com/k2-fsa/sherpa-onnx/releases/download/asr-models/sherpa-onnx-nemo-parakeet-unified-en-0.6b-int8-streaming-1120ms.tar.bz2"),
        ["Multilingual (nemotron-3.5-asr-streaming-0.6b-1120ms-int8-2026-06-11"] = new("sherpa-onnx-nemotron-3.5-asr-streaming-0.6b-1120ms-int8-2026-06-11",
            "https://github.com/k2-fsa/sherpa-onnx/releases/download/asr-models/sherpa-onnx-nemotron-3.5-asr-streaming-0.6b-1120ms-int8-2026-06-11.tar.bz2"),
        ["English Small (streaming-zipformer-en-kroko-2025-08-06)"] = new("sherpa-onnx-streaming-zipformer-en-kroko-2025-08-06",
            "https://github.com/k2-fsa/sherpa-onnx/releases/download/asr-models/sherpa-onnx-streaming-zipformer-en-kroko-2025-08-06.tar.bz2"),
        ["Deutsch/German (streaming-zipformer-de-kroko-2025-08-06)"] = new("sherpa-onnx-streaming-zipformer-de-kroko-2025-08-06",
            "https://github.com/k2-fsa/sherpa-onnx/releases/download/asr-models/sherpa-onnx-streaming-zipformer-de-kroko-2025-08-06.tar.bz2"),
        ["Español/Spanish (streaming-zipformer-es-kroko-2025-08-06)"] = new("sherpa-onnx-streaming-zipformer-es-kroko-2025-08-06",
            "https://github.com/k2-fsa/sherpa-onnx/releases/download/asr-models/sherpa-onnx-streaming-zipformer-es-kroko-2025-08-06.tar.bz2"),
        ["Français/French (streaming-zipformer-fr-kroko-2025-08-06)"] = new("sherpa-onnx-streaming-zipformer-fr-kroko-2025-08-06",
            "https://github.com/k2-fsa/sherpa-onnx/releases/download/asr-models/sherpa-onnx-streaming-zipformer-fr-kroko-2025-08-06.tar.bz2"),
        ["English (nemotron-speech-streaming-en-0.6b-1120ms-int8-2026-04-25)"] = new("sherpa-onnx-nemotron-speech-streaming-en-0.6b-1120ms-int8-2026-04-25",
            "https://github.com/k2-fsa/sherpa-onnx/releases/download/asr-models/sherpa-onnx-nemotron-speech-streaming-en-0.6b-1120ms-int8-2026-04-25.tar.bz2"),
    };
    #endregion
}
