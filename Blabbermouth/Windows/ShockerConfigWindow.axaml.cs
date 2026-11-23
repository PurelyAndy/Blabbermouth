using System.Collections.ObjectModel;
using System.IO.Ports;
using System.Text.Json;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Blabbermouth.Core;
using Blabbermouth.Data;
using Blabbermouth.Data.Shockers;
using DialogHostAvalonia;

namespace Blabbermouth.Windows;

public sealed partial class ShockerConfigWindow : Window
{
    private ObservableCollection<Shocker> ShockerConfigs { get; } = [];
    private ObservableCollection<string> SerialPorts { get; } = [];

    private bool _updatingPortSelections;

    public ShockerConfigWindow()
    {
        InitializeComponent();

        ShockersListControl.ItemsSource = ShockerConfigs;
        PiShockSerialPortsBox.ItemsSource = SerialPorts;
        OpenShockSerialPortsBox.ItemsSource = SerialPorts;
        OpenShockApiUrlBox.Text = Settings.OpenShockApiUrl;

        LoadSerialPorts();
        LoadShockers();
    }

    public async Task ShowErrorAsync(string message, string title)
    {
        await DialogHost.Show(new DialogBox(Dialog, message, title, "OK"), Dialog);
    }

    private void LoadShockers()
    {
        ShockerConfigs.Clear();
        foreach (Shocker shocker in ShockerManager.Shockers)
        {
            ShockerConfigs.Add(shocker.Clone());
        }
    }

    private void LoadSerialPorts()
    {
        _updatingPortSelections = true;

        try
        {
            SerialPorts.Clear();

            string[] ports = SerialPort.GetPortNames();
            if (ports.Length == 0)
            {
                SerialPorts.Add("No serial ports found.");
                SerialPorts.Add("Plug your hub in and click ↺.");
            }
            else
            {
                foreach (string port in ports)
                {
                    SerialPorts.Add(port);
                }
            }

            string savedPiShock = Settings.SerialPortPiShock;
            string savedOpenShock = Settings.SerialPortOpenShock;

            PiShockSerialPortsBox.SelectedItem = SerialPorts.Contains(savedPiShock) ? savedPiShock : null;

            OpenShockSerialPortsBox.SelectedItem = SerialPorts.Contains(savedOpenShock) && savedOpenShock != savedPiShock ? savedOpenShock : null;
        }
        finally
        {
            _updatingPortSelections = false;
        }
    }

    private void PiShockSerialPortsBoxSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        HandleSerialPortSelectionChanged(PiShockSerialPortsBox, OpenShockSerialPortsBox, true);
    }

    private void OpenShockSerialPortsBoxSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        HandleSerialPortSelectionChanged(OpenShockSerialPortsBox, PiShockSerialPortsBox, false);
    }

    private void HandleSerialPortSelectionChanged(ComboBox source, ComboBox other, bool isPiShock)
    {
        if (_updatingPortSelections) return;

        string? selected = source.SelectedItem as string;

        _updatingPortSelections = true;

        try
        {
            if (selected is not null && selected == other.SelectedItem as string)
            {
                other.SelectedItem = null;
            }
        }
        finally
        {
            _updatingPortSelections = false;
        }

        if (isPiShock)
        {
            Settings.SerialPortPiShock = selected ?? "";
            Settings.SerialPortOpenShock = other.SelectedItem as string ?? "";
        }
        else
        {
            Settings.SerialPortOpenShock = selected ?? "";
            Settings.SerialPortPiShock = other.SelectedItem as string ?? "";
        }
    }

    private void AddShockerClicked(object? sender, RoutedEventArgs e)
    {
        ShockerConfigs.Add(new() { HubKind = HubKind.PiShock, ShareCode = "", ApiKey = "" });
    }

    private void RemoveShocker(object? sender, Shocker e)
    {
        ShockerConfigs.Remove(e);
    }

    private async void SaveClicked(object? sender, RoutedEventArgs e)
    {
        ShockerManager.Shockers.Clear();
        foreach (Shocker shocker in ShockerConfigs)
        {
            string? result = ShockerManager.ValidateShocker(shocker);
            if (result is not null)
            {
                await ShowErrorAsync(result, "Invalid shocker configuration");
                return;
            }
        }

        foreach (Shocker shocker in ShockerConfigs)
        {
            ShockerManager.Shockers.Add(shocker.Clone());
        }

        Settings.Shockers = ShockerManager.Shockers;
        Close(true);
    }

    private void CancelClicked(object? sender, RoutedEventArgs e)
    {
        Close(false);
    }

    private void RefreshSerialPortsButtonClicked(object? sender, RoutedEventArgs e)
    {
        LoadSerialPorts();
    }

    private void OpenShockApiUrlBox_OnLostFocus(object? sender, RoutedEventArgs e)
    {
        Settings.OpenShockApiUrl = ShockerManager.OpenShockApiUrl = OpenShockApiUrlBox.Text ?? "";
    }
}


