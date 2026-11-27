using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Blabbermouth.Core;
using Blabbermouth.Data;
using Blabbermouth.Data.Shockers;
using Blabbermouth.Data.Speech;
using Blabbermouth.Platform.Windows;
using Blabbermouth.Util;
using Blabbermouth.Views;
using Blabbermouth.Views.ModelSelection;
using DialogHostAvalonia;
using ModelSelector = Blabbermouth.Views.ModelSelection.ModelSelector;
using Path = Avalonia.Controls.Shapes.Path;

namespace Blabbermouth.Windows;

public sealed partial class MainWindow : Window
{
    public static MainWindow I { get; private set; } = null!;
    private readonly EmbeddedModelSelector _embeddedModelSelector = new();
    private readonly VoskModelSelector _voskModelSelector = new();
    private readonly SherpaOnnxModelSelector _sherpaOnnxModelSelector = new();
    private Grid? _licensesContent;
    private MenuItem? _selectedModeMenuItem;

    public MainWindow()
    {
        InitializeComponent();
        I = this;

        if (!Design.IsDesignMode)
        {
            if (!Directory.Exists(DownloadableModel.DownloadedModelsFolder)) Directory.CreateDirectory(DownloadableModel.DownloadedModelsFolder);
            if (!Directory.Exists(DownloadableModel.TempFolder)) Directory.CreateDirectory(DownloadableModel.TempFolder);
        }
    }

    private void WindowOpened(object? sender, EventArgs e)
    {
        if (this.TryFindResource("ThemeControlLowerColor", ActualThemeVariant, out object? bgObj)
            && bgObj is Color bg
            && this.TryFindResource("ThemeForegroundColor", ActualThemeVariant, out object? fgObj)
            && fgObj is Color fg)
        {
            this.SetTitlebarColors(bg, fg);
        }
    }

    private async void WindowLoaded(object? sender, RoutedEventArgs e)
    {
        LoadShockersFromSettings();

        if (OperatingSystem.IsWindows())
        {
            EmbeddedSpeechLocator.FindModels();
        }
        _embeddedModelSelector.UpdateModels();

        PhraseList.ImportPhrases(Settings.Get<string>("lastPhrases") ?? string.Empty);

        SttManager.AllowMultiplePhrases = AllowMultiplePhrasesMenuOption.IsChecked = Settings.AllowMultiplePhrases;
        SttManager.AllowMultipleOfSamePhrase = AllowMultipleOfSamePhraseMenuOption.IsChecked = Settings.AllowMultipleOfSamePhrase;
        SttManager.DetectBeforeDoneTalking = DetectBeforeDoneTalkingMenuOption.IsChecked = Settings.DetectBeforeDoneTalking;
        SttManager.NextSequenceMode = Settings.NextSequenceMode;

        if (SttManager.NextSequenceMode == NextSequenceMode.Interrupt)
            InterruptCurrentSequenceMenuOption.IsChecked = true;
        else
            WaitForCurrentSequenceMenuOption.IsChecked = true;

        ShockerManager.OpenShockApiUrl = Settings.OpenShockApiUrl;

        string lastModel = Settings.LastModel;
        bool lastModelWasCustom = Settings.LastModelWasCustom;

        switch (SttManager.Kind)
        {
            case SttKind.Embedded:
                _selectedModeMenuItem = EmbeddedMenuOption;
                if (lastModelWasCustom)
                {
                    await EmbeddedModelSelector.SetModelToCustom(lastModel);
                }
                else if (SttManager.SpeechModels.TryGetValue(lastModel, out ModelInformation? existingModel))
                {
                    SttManager.Model = existingModel;
                    SttManager.Kind = SttKind.Embedded;
                    SttManager.ResetRecognizers();
                }
                else if (_embeddedModelSelector.Models.TryGetValue(lastModel, out DownloadableModel? model) && model.IsPresent)
                {
                    string eula = EmbeddedSpeechLocator.GetEula(model.DirectoryPath)!;
                    string version = EmbeddedSpeechLocator.GetVersion(model.DirectoryPath)!;
                    SttManager.Model = new(eula, model.DirectoryPath, version);
                    SttManager.Kind = SttKind.Embedded;
                    SttManager.ResetRecognizers();
                }
                else
                {
                    await ShowEmbeddedModelDialogAsync();
                }
                break;
            case SttKind.Vosk:
                _selectedModeMenuItem = VoskMenuOption;
                if (lastModelWasCustom)
                {
                    SttManager.Model = new("N/A", lastModel, "N/A");
                    SttManager.Kind = SttKind.Vosk;
                    SttManager.ResetRecognizers();
                }
                else if (_voskModelSelector.Models.TryGetValue(lastModel, out DownloadableModel? model) && model.IsPresent)
                {
                    SttManager.Model = new("N/A", model.DirectoryPath, "N/A");
                    SttManager.Kind = SttKind.Vosk;
                    SttManager.ResetRecognizers();
                }
                else
                {
                    await ShowVoskModelDialogAsync();
                }
                break;
            case SttKind.SherpaOnnx:
                _selectedModeMenuItem = SherpaOnnxMenuOption;
                if (lastModelWasCustom)
                {
                    SttManager.Model = new("N/A", lastModel, "N/A");
                    SttManager.Kind = SttKind.SherpaOnnx;
                    SttManager.ResetRecognizers();
                }
                else if (_sherpaOnnxModelSelector.Models.TryGetValue(lastModel, out DownloadableModel? model) && model.IsPresent)
                {
                    SttManager.Model = new("N/A", model.DirectoryPath, "N/A");
                    SttManager.Kind = SttKind.SherpaOnnx;
                    SttManager.ResetRecognizers();
                }
                else
                {
                    await ShowSherpaOnnxModelDialogAsync();
                }
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(SttManager.Kind), "Invalid STT kind in settings");
        }

        _selectedModeMenuItem.IsChecked = true;

        //UpdateMenuItem.IsVisible = await UpdateChecker.ShowUpdateNotificationIfAvailable(Dialog);
        (string Version, string Changelog)? updateInfo = await UpdateChecker.CheckAsync();

        if (updateInfo is not null)
        {
            (string newVersion, string changelog) = updateInfo.Value;

            UpdateMenuItem.IsVisible = true;
            object? result = await DialogHost.Show(new DialogBox(Dialog,
                $"Version {newVersion} of Blabbermouth is available.\n" +
                $"Please download it, it probably has important bugfixes.",
                "Please update.", "Open Download Page", "Show Changelog", "No"), Dialog);

            if (result is "Open Download Page")
            {
                await UpdateChecker.OpenLatestVersionPage();
            }
            else if (result is "Show Changelog")
            {
                object? result2 = await DialogHost.Show(new DialogBox(Dialog,
                    $"Version {newVersion} Changelog:\n\n{changelog}",
                    "Changelog", "Open Download Page", "No"), Dialog);

                if (result2 is "Open Download Page")
                {
                    await UpdateChecker.OpenLatestVersionPage();
                }
            }
        }
    }

    private async Task<object?> ShowModelDialogAsync(ModelSelector selectorControl)
    {
        return await DialogHost.Show(selectorControl, Dialog);
    }

    private void CollapseButtonClick(object? sender, RoutedEventArgs e)
    {
        CollapsableGrid.IsVisible = !CollapsableGrid.IsVisible;
        CollapseButton.Content = new Path
        {
            Data = CollapsableGrid.IsVisible
                ? Geometry.Parse("M 0 0 L 64 12 L 128 0")
                : Geometry.Parse("M 0 12 L 64 0 L 128 12"),
            Stroke = Brushes.White,
            StrokeThickness = 2,
            Stretch = Stretch.Fill,
        };
    }

    private async void StartStopButtonClicked(object? sender, RoutedEventArgs e)
    {
        SttManager.Enabled = !SttManager.Enabled;
        if (SttManager.Enabled)
        {
            string? validationError = ShockerManager.ValidateShockers();
            if (validationError is not null)
            {
                await ShowErrorAsync(validationError, "Cannot start Blabbermouth");
                SttManager.Enabled = false;
                return;
            }

            SttManager.UpdateRecognizers();
            StartStopButton.Content = "Stop Blabbermouth";
        }
        else
        {
            SttManager.DisposeRecognizers();
            StartStopButton.Content = "Start Blabbermouth";
        }
    }

    private void SaveCredentials(object? sender, RoutedEventArgs e)
    {
        SaveShockersToSettings();
    }

    private void ForgetCredentials(object? sender, RoutedEventArgs e)
    {
        Settings.Shockers = [];
        Settings.SerialPortPiShock = "";
        Settings.SerialPortOpenShock = "";
    }

    private async void ExportPhrases(object? sender, RoutedEventArgs e)
    {
        IStorageFile? file = await StorageProvider.SaveFilePickerAsync(new()
        {
            SuggestedStartLocation = await StorageProvider.TryGetFolderFromPathAsync(Settings.LastLocation!),
            FileTypeChoices =
            [
                new("JSON")
                {
                    Patterns = ["*.json"],
                },
            ],
        });

        if (file == null) return;

        Settings.LastLocation = System.IO.Path.GetDirectoryName(file.Path.LocalPath);
        string json = JsonSerializer.Serialize(PhraseList.Phrases, JsonContext.Default.ListPhraseEntry);
        await File.WriteAllTextAsync(file.Path.LocalPath, json);
    }

    private async void ImportPhrases(object? sender, RoutedEventArgs e)
    {
        IReadOnlyList<IStorageFile?> files = await StorageProvider.OpenFilePickerAsync(new()
        {
            SuggestedStartLocation = await StorageProvider.TryGetFolderFromPathAsync(Settings.LastLocation!),
            AllowMultiple = false,
            FileTypeFilter =
            [
                new("JSON")
                {
                    Patterns = ["*.json"],
                },
            ],
        });

        if (files.Count <= 0 || files[0] == null) return;

        IStorageFile file = files[0]!;
        Settings.LastLocation = System.IO.Path.GetDirectoryName(file.Path.LocalPath);
        string json = await File.ReadAllTextAsync(file.Path.LocalPath);

        try
        {
            PhraseList.ImportPhrases(json);
        }
        catch (JsonException)
        {
            await ShowErrorAsync(
                "The selected file does not contain valid phrase data.\n" +
                "Please select a different file or ensure the file is correctly formatted.",
                "Failed to import phrases");
        }
    }

    private async Task HandleModeSelectionAsync(MenuItem menuItem, ModelSelector selector)
    {
        object? result = await ShowModelDialogAsync(selector);

        if (result is null)
        {
            menuItem.IsChecked = false;
            _selectedModeMenuItem?.IsChecked = true;
        }
        else
        {
            _selectedModeMenuItem = menuItem;
        }
    }

    private async Task ShowEmbeddedModelDialogAsync() => await HandleModeSelectionAsync(EmbeddedMenuOption, _embeddedModelSelector);
    private async Task ShowVoskModelDialogAsync() => await HandleModeSelectionAsync(VoskMenuOption, _voskModelSelector);
    private async Task ShowSherpaOnnxModelDialogAsync() => await HandleModeSelectionAsync(SherpaOnnxMenuOption, _sherpaOnnxModelSelector);

    private void EmbeddedSpeechModeSelected(object? sender, RoutedEventArgs e) => _ = ShowEmbeddedModelDialogAsync();
    private void VoskModeSelected(object? sender, RoutedEventArgs e) => _ = ShowVoskModelDialogAsync();
    private void SherpaOnnxModeSelected(object? sender, RoutedEventArgs e) => _ = ShowSherpaOnnxModelDialogAsync();

    private void ShowLicenses(object? sender, RoutedEventArgs e)
    {
        if (_licensesContent is null)
        {
            Button close = new() { Content = "Close" };
            close.Click += (_, _) => Dialog.CloseDialogCommand.Execute(null);

            WrapPanel top = new()
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Center,
            };
            StackPanel panel = new() { Margin = new(10) };
            int i = 0;
            foreach (KeyValuePair<string, string> keyValuePair in Licenses.LicenseDict)
            {
                StackPanel group = new()
                {
                    Background = new SolidColorBrush(Color.FromArgb(
                        (byte)(255 * (i++ % 2 == 0 ? 0.1 : 0.2)), 255, 255, 255)),
                    Margin = new(0, 0, 0, 20),
                };
                SelectableTextBlock name = new()
                {
                    Text = keyValuePair.Key,
                    FontWeight = FontWeight.Bold,
                    FontSize = 16,
                    HorizontalAlignment = HorizontalAlignment.Center,
                };
                SelectableTextBlock license = new()
                {
                    Text = keyValuePair.Value,
                    TextWrapping = TextWrapping.Wrap,
                    FontSize = 10,
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                };
                group.Children.Add(name);
                group.Children.Add(license);
                panel.Children.Add(group);
                Button scrollToButton = new()
                {
                    Content = keyValuePair.Key,
                    FontSize = 10,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Margin = new(1),
                };
                scrollToButton.Click += (_, _) =>
                {
                    group.BringIntoView();
                };
                top.Children.Add(scrollToButton);
            }
            ScrollViewer scroll = new()
            {
                Content = panel,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                MaxHeight = 320,
                VerticalAlignment = VerticalAlignment.Stretch,
            };
            _licensesContent = new();
            _licensesContent.RowDefinitions.Add(new(GridLength.Auto));
            _licensesContent.RowDefinitions.Add(new(GridLength.Auto));
            _licensesContent.RowDefinitions.Add(new(GridLength.Auto));
            _licensesContent.Children.Add(top);
            _licensesContent.Children.Add(scroll);
            _licensesContent.Children.Add(close);
            Grid.SetRow(top, 0);
            Grid.SetRow(scroll, 1);
            Grid.SetRow(close, 2);
        }
        DialogHost.Show(_licensesContent, Dialog);
    }

    private async void AboutClicked(object? sender, RoutedEventArgs e)
    {
        await DialogHost.Show(new AboutView(Dialog), Dialog);
    }

    public static async Task ShowErrorAsync(string message, string title)
    {
        await DialogHost.Show(new DialogBox(I.Dialog, message, title, "OK"), I.Dialog);
    }

    public static void CloseDialog(object? parameter = null)
    {
        I.Dialog.CloseDialogCommand.Execute(parameter);
    }

    public static void FinishDialog()
    {
        CloseDialog(new());
    }

    public static void SaveLastPhrases()
    {
        Settings.LastPhrases = I.PhraseList.Phrases;
    }

    private void Window_OnClosing(object? sender, WindowClosingEventArgs e)
    {
        SaveLastPhrases();
    }

    private void AllowMultiplePhrasesClicked(object? sender, RoutedEventArgs e)
    {
        SttManager.AllowMultiplePhrases = Settings.AllowMultiplePhrases = AllowMultiplePhrasesMenuOption.IsChecked;
    }

    private void AllowMultipleOfSamePhraseClicked(object? sender, RoutedEventArgs e)
    {
        SttManager.AllowMultipleOfSamePhrase = Settings.AllowMultipleOfSamePhrase = AllowMultipleOfSamePhraseMenuOption.IsChecked;
    }

    private void DetectBeforeDoneTalkingClicked(object? sender, RoutedEventArgs e)
    {
        SttManager.DetectBeforeDoneTalking = Settings.DetectBeforeDoneTalking = DetectBeforeDoneTalkingMenuOption.IsChecked;
    }

    private async void UpdateClicked(object? sender, RoutedEventArgs e)
    {
        await UpdateChecker.OpenLatestVersionPage();
    }

    private async void ShockerConfigButtonClicked(object? sender, RoutedEventArgs e)
    {
        ShockerConfigWindow window = new();
        await window.ShowDialog<bool>(this);
    }

    private static void LoadShockersFromSettings()
    {
        ShockerManager.Shockers.Clear();
        ShockerManager.Shockers.AddRange(Settings.Shockers);
    }

    private static void SaveShockersToSettings()
    {
        Settings.Shockers = ShockerManager.Shockers;
        if (ShockerManager.SerialPortPS is { IsOpen: true })
        {
            Settings.SerialPortPiShock = ShockerManager.SerialPortPS.PortName;
        }
        if (ShockerManager.SerialPortOS is { IsOpen: true })
        {
            Settings.SerialPortOpenShock = ShockerManager.SerialPortOS.PortName;
        }
    }

    private void Dialog_OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            CloseDialog();
        }
    }

    private void EStopClicked(object? sender, RoutedEventArgs e)
    {
        _ = ShockerManager.Operate(0, 1000, ShockerAction.End);
    }

    private void InterruptSequenceClicked(object? sender, RoutedEventArgs e)
    {
        SttManager.NextSequenceMode = Settings.NextSequenceMode = NextSequenceMode.Interrupt;
        InterruptCurrentSequenceMenuOption.IsChecked = true;
        WaitForCurrentSequenceMenuOption.IsChecked = false;
    }

    private void WaitForSequenceClicked(object? sender, RoutedEventArgs e)
    {
        SttManager.NextSequenceMode = Settings.NextSequenceMode = NextSequenceMode.Wait;
        WaitForCurrentSequenceMenuOption.IsChecked = true;
        InterruptCurrentSequenceMenuOption.IsChecked = false;
    }
}