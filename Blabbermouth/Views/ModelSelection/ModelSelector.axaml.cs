using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Blabbermouth.Core;
using Blabbermouth.Data;
using Blabbermouth.Data.Speech;

namespace Blabbermouth.Views.ModelSelection;

public partial class ModelSelector : UserControl
{
    protected CancellationTokenSource? DownloadCts;

    protected string? SelectedModelName => ModelSelect.SelectedItem as string;
    protected string CustomModelPathValue => CustomModelPath.Text ?? string.Empty;

    protected ModelSelector()
    {
        InitializeComponent();
        SubheaderText.IsVisible = false;
        CustomPathHintText.IsVisible = false;
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        DownloadCts?.Dispose();
        DownloadCts = null;
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        DownloadCts?.Cancel();
        DownloadCts?.Dispose();
        DownloadCts = null;
    }

    protected virtual async Task ContinueClicked(){}

    private bool _isDownloading;

    protected void StartDownload()
    {
        _isDownloading = true;
        ContinueButton.Content = "Cancel";
    }

    protected void EndDownload()
    {
        _isDownloading = false;
        ContinueButton.Content = "Continue";
    }

    private async void ContinueButtonClicked(object? sender, RoutedEventArgs e)
    {
        if (_isDownloading)
        {
            DownloadCts?.Cancel();
            return;
        }
        await ContinueClicked();
    }

    protected void Configure(string header, string? subheader = null, string? customPathHint = null,
        string? linkText = null, Uri? linkUri = null)
    {
        HeaderText.Text = header;

        SubheaderText.Text = subheader ?? string.Empty;
        SubheaderText.IsVisible = !string.IsNullOrWhiteSpace(SubheaderText.Text);

        CustomPathHintText.Text = customPathHint ?? string.Empty;
        CustomPathHintText.IsVisible = !string.IsNullOrWhiteSpace(CustomPathHintText.Text);

        if (!string.IsNullOrWhiteSpace(linkText) && linkUri != null)
        {
            ModelsLink.Content = linkText;
            ModelsLink.NavigateUri = linkUri;
            ModelsLink.IsVisible = true;
        }
        else
        {
            ModelsLink.IsVisible = false;
        }
    }

    private void ModelSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        CustomModelPath.Text = string.Empty;
        if (SelectedModelName is not { } selectedModel) return;
        if (!Models.TryGetValue(selectedModel, out DownloadableModel? model))
            DownloadProgressBar.Value = 100;
        else
            DownloadProgressBar.Value = model.IsPresent ? 100 : 0;
    }

    private async void BrowseButtonClicked(object? sender, RoutedEventArgs e)
    {
        IStorageProvider? storageProvider = TopLevel.GetTopLevel(this)?.StorageProvider;
        if (storageProvider == null) return;

        string lastLocation = Settings.LastLocation;
        IStorageFolder? startLocation = null;
        if (!string.IsNullOrWhiteSpace(lastLocation))
        {
            startLocation = await storageProvider.TryGetFolderFromPathAsync(lastLocation);
        }

        IReadOnlyList<IStorageFolder> result = await storageProvider.OpenFolderPickerAsync(new()
        {
            AllowMultiple = false,
            SuggestedStartLocation = startLocation,
        });

        if (result.Count <= 0) return;

        string selectedPath = result[0].Path.LocalPath;
        Settings.LastLocation = selectedPath;
        CustomModelPath.Text = selectedPath;
        ModelSelect.SelectedItem = null;
    }

    public virtual Dictionary<string, DownloadableModel> Models { get; } = [];
}

