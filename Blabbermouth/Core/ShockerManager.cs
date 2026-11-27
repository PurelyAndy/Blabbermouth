using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO.Ports;
using System.Linq;
using System.Threading.Tasks;
using Blabbermouth.Data;
using Blabbermouth.Data.Shockers;
using Blabbermouth.Util;

namespace Blabbermouth.Core;

public static class ShockerManager
{
    public static readonly List<Shocker> Shockers = [];
    public static SerialPort? SerialPortPS;
    public static SerialPort? SerialPortOS;
    public static string OpenShockApiUrl = "";

    public static async Task<Result[]> Operate(int intensity, int ms, ShockerAction op)
    {
        var results = new Task<Result>[Shockers.Count];
        for (int i = 0; i < Shockers.Count; i++)
        {
            results[i] = Shockers[i].Operate(intensity, ms, op);
        }
        return await Task.WhenAll(results);
    }

    public static async Task<Result[]> Operate(int intensity, double seconds, ShockerAction op)
    {
        int ms = (int)(seconds * 1000);
        return await Operate(intensity, ms, op);
    }

    public static void ResetSerialPort(string port, HubKind kind)
    {
        ref SerialPort? portToReset = ref kind == HubKind.PiShock ? ref SerialPortPS : ref SerialPortOS;
        ref SerialPort? otherPort = ref kind == HubKind.PiShock ? ref SerialPortOS : ref SerialPortPS;
        portToReset?.Dispose();
        if (otherPort?.PortName?.ToLowerInvariant().Equals(port, StringComparison.InvariantCultureIgnoreCase) == true)
        {
            otherPort.Dispose();
            otherPort = null;
        }

        portToReset = new(port, 115200)
        {
            Parity = Parity.None,
            DataBits = 8,
            StopBits = StopBits.One,
            NewLine = kind == HubKind.PiShock ? "\n" : "\r\n",
        };

        if (!OperatingSystem.IsWindows())
        {
            portToReset.ReadTimeout = 3000;
        }
        portToReset.Open();
    }

    public static string? ValidateShocker(Shocker shocker)
    {
        if (shocker.HubKind == HubKind.PiShock)
        {
            if (!shocker.IsSerial)
            {
                if (string.IsNullOrWhiteSpace(shocker.ShareCode) || string.IsNullOrWhiteSpace(shocker.ApiKey))
                {
                    return "One of the enabled API PiShock shockers is missing a share code or API key. Please fix it in the shocker configuration menu.";
                }

                return null;
            }

            if (string.IsNullOrWhiteSpace(shocker.ShockerID) || !int.TryParse(shocker.ShockerID, out int shockerId) || shockerId < 0)
            {
                return "One of the enabled serial PiShock shockers has an invalid shocker ID. Please fix it in the shocker configuration menu.";
            }
        }
        else
        {
            if (!shocker.IsSerial)
            {
                if (string.IsNullOrWhiteSpace(shocker.ShockerID) || string.IsNullOrWhiteSpace(shocker.ApiKey))
                {
                    return "One of the enabled API OpenShock shockers is missing a shocker UUID or an API key. Please fix it in the shocker configuration menu.";
                }

                if (!Guid.TryParse(shocker.ShockerID, out _))
                {
                    return "One of the enabled API OpenShock shockers has an invalid shocker UUID. Please fix it in the shocker configuration menu.";
                }

                return null;
            }

            if (string.IsNullOrWhiteSpace(shocker.ShockerID) || !ushort.TryParse(shocker.ShockerID, out _))
            {
                return "One of the enabled serial OpenShock shockers has an invalid shocker ID. Please fix it in the shocker configuration menu.";
            }

            if (shocker.Model is null)
            {
                return "One of the enabled serial OpenShock shockers has an invalid model. Please fix it in the shocker configuration menu.";
            }
        }

        if (!shocker.IsEnabled)
        {
            return null;
        }

        string port = shocker.HubKind == HubKind.PiShock ? Settings.SerialPortPiShock : Settings.SerialPortOpenShock;
        if (string.IsNullOrWhiteSpace(port) || port.StartsWith("No serial ports") || port.StartsWith("Plug your hub"))
        {
            return $"A serial shocker {shocker.HubKind} is enabled, but no valid serial port is selected. Open the shocker configuration menu and select a port or disable the offending shocker.";
        }

        try
        {
            SerialPort? toReset = shocker.HubKind == HubKind.PiShock ? SerialPortPS : SerialPortOS;
            if (toReset is null || !toReset.IsOpen || !string.Equals(toReset.PortName, port, StringComparison.OrdinalIgnoreCase))
            {
                ResetSerialPort(port, shocker.HubKind);
            }
        }
        catch (UnauthorizedAccessException)
        {
            return $"Access to the selected {shocker.HubKind} serial port is denied. Make sure no other applications are using the port and try running Blabbermouth as an administrator.";
        }
        catch (Exception ex)
        {
            return $"Failed to open the selected serial port:\n{ex.Message}";
        }

        return null;
    }

    public static string? ValidateShockers()
    {
        List<Shocker> enabledShockers = Shockers.Where(shocker => shocker.IsEnabled).ToList();
        if (enabledShockers.Count == 0)
        {
            return "No shockers are enabled. Open the shocker configuration menu and add or enable at least one shocker.";
        }

        foreach (Shocker shocker in enabledShockers)
        {
            return ValidateShocker(shocker);
        }

        return null;
    }
}
