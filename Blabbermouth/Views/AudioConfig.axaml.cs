using System;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Blabbermouth.Core;
using SoundFlow.Backends.MiniAudio;
using SoundFlow.Structs;

namespace Blabbermouth.Views;

public sealed partial class AudioConfig : UserControl
{
    public string? SelectedMicDeviceName => GetSelectedAudioDeviceName(MicInputComboBox);
    public string? SelectedSpeakersDeviceName => GetSelectedAudioDeviceName(SpeakersInputComboBox);

    public AudioConfig()
    {
        InitializeComponent();
    }

    private void PopulateAudioDevices(object? sender, RoutedEventArgs e)
    {
        MicInputComboBox.Items.Clear();
        SpeakersInputComboBox.Items.Clear();

        using MiniAudioEngine engine = new();

        string lastMic = Settings.MicDevice;
        bool setToLastMic = false;
        foreach (DeviceInfo device in engine.CaptureDevices)
        {
            MicInputComboBox.Items.Add(new ComboBoxItem
            {
                Content = device.Name,
                Tag = device.Name,
            });
            if (!string.IsNullOrEmpty(lastMic) && device.Name == lastMic)
            {
                MicInputComboBox.SelectedIndex = MicInputComboBox.Items.Count - 1;
                setToLastMic = true;
            }
            if (device.IsDefault && !setToLastMic)
            {
                MicInputComboBox.SelectedIndex = MicInputComboBox.Items.Count - 1;
            }
        }

        string lastSpeaker = Settings.SpeakerDevice;
        bool setToLastSpeaker = false;
        foreach (DeviceInfo device in OperatingSystem.IsWindows() ? engine.PlaybackDevices : engine.CaptureDevices)
        {
            SpeakersInputComboBox.Items.Add(new ComboBoxItem
            {
                Content = device.Name,
                Tag = device.Name,
            });
            if (!string.IsNullOrEmpty(lastSpeaker) && device.Name == lastSpeaker)
            {
                SpeakersInputComboBox.SelectedIndex = SpeakersInputComboBox.Items.Count - 1;
                setToLastSpeaker = true;
            }
            if (device.IsDefault && !setToLastSpeaker)
            {
                SpeakersInputComboBox.SelectedIndex = SpeakersInputComboBox.Items.Count - 1;
            }
        }

        if (MicInputComboBox.Items.Count > 0 && MicInputComboBox.SelectedIndex < 0)
        {
            MicInputComboBox.SelectedIndex = 0;
        }

        if (SpeakersInputComboBox.Items.Count > 0 && SpeakersInputComboBox.SelectedIndex < 0)
        {
            SpeakersInputComboBox.SelectedIndex = 0;
        }

        SttManager.ListenToMic = (MicCheckBox.IsChecked = Settings.UseMic) ?? false;
        SttManager.ListenToSpeakers = (SpeakersCheckBox.IsChecked = Settings.UseSpeaker) ?? false;
    }

    private static string? GetSelectedAudioDeviceName(ComboBox comboBox)
    {
        return comboBox.SelectedItem switch
        {
            ComboBoxItem item => item.Tag?.ToString(),
            _ => null,
        };
    }

    private void MicCheckBoxChanged(object? sender, RoutedEventArgs e)
    {
        Settings.UseMic = SttManager.ListenToMic = MicCheckBox.IsChecked == true;
        if (SttManager.Enabled)
            SttManager.UpdateMicRecognizer();
    }

    private void SpeakersCheckBoxChanged(object? sender, RoutedEventArgs e)
    {
        Settings.UseSpeaker = SttManager.ListenToSpeakers = SpeakersCheckBox.IsChecked == true;
        if (SttManager.Enabled)
            SttManager.UpdateSpeakersRecognizer();
    }

    private void MicInputChanged(object? sender, SelectionChangedEventArgs e)
    {
        Settings.MicDevice = SelectedMicDeviceName ?? "";
        if (SttManager.Enabled)
            SttManager.UpdateMicRecognizer();
    }

    private void SpeakersInputChanged(object? sender, SelectionChangedEventArgs e)
    {
        Settings.SpeakerDevice = SelectedSpeakersDeviceName ?? "";
        if (SttManager.Enabled)
            SttManager.UpdateSpeakersRecognizer();
    }
}