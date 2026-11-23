using System;
using System.Globalization;
using System.IO.Ports;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Data.Converters;
using Avalonia.Interactivity;
using Avalonia.Media;
using Blabbermouth.Core;
using Blabbermouth.Data;
using Blabbermouth.Data.Shockers;
using Blabbermouth.Util;
using Blabbermouth.Windows;

namespace Blabbermouth.Views;

public sealed partial class ShockerConfig : UserControl
{
    private Shocker? CurrentShocker => DataContext as Shocker;
    public static Array AllShockerModels => Enum.GetValues<ShockerModel>();
    public event EventHandler<Shocker>? Remove;


    public ShockerConfig()
    {
        InitializeComponent();
        DataContextChanged += (_, _) => UpdateModePresentation();
        RemoveButton.Click += (_, _) => Remove?.Invoke(this, CurrentShocker!);
        UpdateModePresentation();
    }

    private void RemoveClicked(object? sender, RoutedEventArgs e)
    {
        if (CurrentShocker is null) return;

        Remove?.Invoke(this, CurrentShocker);
    }

    private void UpdateModePresentation()
    {
        if (CurrentShocker is null) return;

        ApiGridPiShock.IsVisible = !CurrentShocker.IsSerial && CurrentShocker.HubKind == HubKind.PiShock;
        ApiGridOpenShock.IsVisible = !CurrentShocker.IsSerial && CurrentShocker.HubKind == HubKind.OpenShock;
        SerialGridPiShock.IsVisible = CurrentShocker.IsSerial && CurrentShocker.HubKind == HubKind.PiShock;
        SerialGridOpenShock.IsVisible = CurrentShocker.IsSerial && CurrentShocker.HubKind == HubKind.OpenShock;
        ModeButton.Content = CurrentShocker.IsSerial ? "Use API credentials" : "Use serial port";
    }

    private void ToggleModeClicked(object? sender, RoutedEventArgs e)
    {
        if (CurrentShocker is null) return;

        CurrentShocker.IsSerial = !CurrentShocker.IsSerial;
        UpdateModePresentation();
    }

    private void CycleKindClicked(object? sender, RoutedEventArgs e)
    {
        if (CurrentShocker is null) return;

        CurrentShocker.HubKind = CurrentShocker.HubKind.Cycle();
        UpdateModePresentation();
    }

    private async void TestClicked(object? sender, RoutedEventArgs e)
    {
        if (CurrentShocker is null) return;

        string? result = await TestShockerAsync(CurrentShocker);
        if (result is null)
        {
            await GetParentWindow().ShowErrorAsync("The selected shocker test command was sent successfully.", "Test succeeded!");
        }
        else
        {
            await GetParentWindow().ShowErrorAsync(result, "Test failed");
        }
    }

    private static async Task<string?> TestShockerAsync(Shocker shocker)
    {
        if (shocker.IsSerial)
        {
            string port = shocker.HubKind == HubKind.PiShock ? Settings.SerialPortPiShock : Settings.SerialPortOpenShock;
            SerialPort? portToUse = shocker.HubKind == HubKind.PiShock ? ShockerManager.SerialPortPS : ShockerManager.SerialPortOS;

            if (string.IsNullOrWhiteSpace(port))
            {
                return $"No serial port has been selected. Select your {shocker.HubKind} serial port in the shocker configuration window first.";
            }

            if (portToUse is null || !portToUse.IsOpen || !string.Equals(portToUse.PortName, port, StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    ShockerManager.ResetSerialPort(port, shocker.HubKind);
                }
                catch (UnauthorizedAccessException)
                {
                    return $"Access to the selected {shocker.HubKind} serial port is denied. Make sure no other applications are using the port, and try running Blabbermouth as an administrator.";
                }
            }
        }

        Result result = await shocker.Operate(50, 1000, ShockerAction.Vibrate);
        return result.Message;
    }

    private ShockerConfigWindow GetParentWindow()
    {
        if (VisualRoot is ShockerConfigWindow window)
        {
            return window;
        }

        throw new InvalidOperationException("ShockerConfig must be hosted inside a ShockerConfigWindow.");
    }
}
