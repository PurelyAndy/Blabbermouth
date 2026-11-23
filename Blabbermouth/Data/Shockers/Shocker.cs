using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Blabbermouth.Core;
using Blabbermouth.Util;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Blabbermouth.Data.Shockers;

public sealed partial class Shocker : ObservableObject
{
    private static readonly HttpClient Client = new();

    public bool IsSerial { get; set; }
    [ObservableProperty] public partial HubKind HubKind { get; set; }
    [ObservableProperty] public partial bool IsEnabled { get; set; } = true;
    public string? ShareCode { get; set; }
    public string? ApiKey { get; set; }
    public string? ShockerID { get; set; }
    public ShockerModel? Model { get; set; }

    public Shocker Clone()
    {
        return HubKind == HubKind.PiShock
            ? IsSerial
                ? new Shocker { IsSerial = true, HubKind = HubKind.PiShock, IsEnabled = IsEnabled, ShockerID = ShockerID ?? "" }
                : new Shocker { IsSerial = false, HubKind = HubKind.PiShock, IsEnabled = IsEnabled, ShareCode = ShareCode ?? "", ApiKey = ApiKey ?? "" }
            : IsSerial
                ? new Shocker { IsSerial = true, HubKind = HubKind.OpenShock, IsEnabled = IsEnabled, ShockerID = ShockerID ?? "", Model = Model ?? ShockerModel.CaiXianlin }
                : new Shocker { IsSerial = false, HubKind = HubKind.OpenShock, IsEnabled = IsEnabled, ShockerID = ShockerID ?? "", ApiKey = ApiKey ?? "" };
    }

    public async Task<Result> Operate(int intensity, int ms, ShockerAction op)
    {
        if (!IsEnabled) return new Success();

        if (HubKind == HubKind.PiShock)
        {
            if (IsSerial)
            {
                if (!int.TryParse(ShockerID, out int shockerID) || shockerID < 0)
                {
                    return new Failure("Invalid Shocker ID");
                }

                PiShockSerialPayload payload = new()
                {
                    cmd = "operate",
                    value = new PiShockSerialOperation
                    {
                        id = shockerID,
                        op = op.ToString().ToLowerInvariant(),
                        duration = ms,
                        intensity = intensity,
                    },
                };
                string json = JsonSerializer.Serialize(payload, JsonContext.Default.PiShockSerialPayload);

                if (ShockerManager.SerialPortPS is not { IsOpen: true })
                {
                    if (!string.IsNullOrEmpty(Settings.SerialPortPiShock))
                    {
                        ShockerManager.ResetSerialPort(Settings.SerialPortPiShock, HubKind.PiShock);
                    }

                    if (ShockerManager.SerialPortPS is not { IsOpen: true })
                    {
                        return new Failure("Serial port is not open. Please test your connection and try again.");
                    }
                }
                try
                {
                    ShockerManager.SerialPortPS.WriteLine(json);
                }
                catch (Exception e)
                {
                    return new Failure($"Failed to send command over serial port:\n{e}");
                }

                return new Success();
            }
            else
            {
                if (string.IsNullOrEmpty(ShareCode) || string.IsNullOrEmpty(ApiKey))
                    return new Failure("PiShock not configured");

                PiShockApiPayload body = new()
                {
                    AgentName = "Blabbermouth",
                    Duration = ms,
                    Intensity = intensity,
                    Operation = (int)op,
                };

                string json = JsonSerializer.Serialize(body, JsonContext.Default.PiShockApiPayload);
                HttpContent content = new StringContent(json, Encoding.UTF8, "application/json")
                {
                    Headers =
                    {
                        { "x-pishock-api-key", ApiKey },
                    },
                };
                using HttpResponseMessage response = await Client.PostAsync($"https://api.pishock.com/Shockers/OperateByShare/{ShareCode}", content);
                if (response.IsSuccessStatusCode)
                {
                    return new Success();
                }

                string result = await response.Content.ReadAsStringAsync();

                return new Failure(response.StatusCode switch
                {
                    HttpStatusCode.Unauthorized => "The API key you provided is not valid.",
                    HttpStatusCode.Forbidden => $"Forbidden.\n{result}\nSend @PurelyAndy a screenshot of this message in the Blabbermouth thread in the PiShock Discord server.",
                    HttpStatusCode.NotFound => "The share code you provided is not valid.",
                    HttpStatusCode.MethodNotAllowed => $"The share code you provided does not have permission to perform a {op.ToString().ToLowerInvariant()} operation.",
                    HttpStatusCode.NotAcceptable => "You must update your PiShock to V3 firmware.",
                    HttpStatusCode.Gone => "The share code you provided is locked.",
                    HttpStatusCode.PreconditionFailed => "The intensity is above the maximum allowed for the share code you provided.",
                    HttpStatusCode.RequestedRangeNotSatisfiable => "The duration is above the maximum allowed for the share code you provided.",
                    HttpStatusCode.ServiceUnavailable => "The share code you provided or the shocker it is tied to is currently paused.",
                    _ => $"Unexpected response from PiShock API: {response.StatusCode} {response.ReasonPhrase}\n{result}\nSend @PurelyAndy a screenshot of this message in the Blabbermouth thread in the PiShock Discord server.",
                });
            }
        }
        if (HubKind == HubKind.OpenShock)
        {
            var osOp = (ShockerActionOS)op;
            if (IsSerial)
            {
                if (!int.TryParse(ShockerID, out int shockerID) || shockerID < 0)
                {
                    return new Failure("Invalid Shocker ID");
                }

                if (Model is null)
                {
                    return new Failure("Shocker model is not set");
                }

                if (!ushort.TryParse(ShockerID, out ushort shockerIDUShort))
                {
                    return new Failure("Invalid Shocker ID");
                }

                OpenShockSerialOperation payload = new()
                {
                    id = shockerIDUShort,
                    model = Model!.ToString()!.ToLowerInvariant(),
                    type = osOp.ToString().ToLowerInvariant(),
                    durationMs = (ushort)ms,
                    intensity = (byte)(intensity * 2.55),
                };
                string json = JsonSerializer.Serialize(payload, JsonContext.Default.OpenShockSerialOperation);
                string message = $"rftransmit {json}";

                if (ShockerManager.SerialPortOS is not { IsOpen: true })
                {
                    if (!string.IsNullOrEmpty(Settings.SerialPortOpenShock))
                    {
                        ShockerManager.ResetSerialPort(Settings.SerialPortOpenShock, HubKind.OpenShock);
                    }

                    if (ShockerManager.SerialPortOS is not { IsOpen: true })
                    {
                        return new Failure("OpenShock serial port is not open. Please test your connection and try again.");
                    }
                }
                try
                {
                    ShockerManager.SerialPortOS.WriteLine(message);
                }
                catch (Exception e)
                {
                    return new Failure($"Failed to send command over serial port:\n{e}");
                }

                return new Success();
            }
            else
            {
                if (string.IsNullOrEmpty(ShockerID) || string.IsNullOrEmpty(ApiKey))
                    return new Failure("OpenShock not configured");

                OpenShockApiPayload body = new()
                {
                    customName = "Blabbermouth",
                    shocks =
                    [
                        new()
                        {
                            id = ShockerID,
                            duration = ms,
                            intensity = intensity,
                            type = osOp.ToString().ToLowerInvariant(),
                            exclusive = false,
                        },
                    ],
                };

                string json = JsonSerializer.Serialize(body, JsonContext.Default.OpenShockApiPayload);

                using HttpRequestMessage request = new(HttpMethod.Post, ShockerManager.OpenShockApiUrl);
                request.Headers.Add("Open-Shock-Token", ApiKey);
                request.Headers.Add("User-Agent", "Blabbermouth/1.0");
                request.Content = new StringContent(json, Encoding.UTF8, "application/json");

                using HttpResponseMessage response = await Client.SendAsync(request);

                if (response.IsSuccessStatusCode)
                {
                    return new Success();
                }

                string result = await response.Content.ReadAsStringAsync();

                return new Failure($"Error {response.StatusCode}:\n\n{result}");
            }
        }

        throw new InvalidOperationException($"Shocker has no valid HubKind? {HubKind}");
    }
}

// ReSharper disable InconsistentNaming
// ReSharper disable UnusedAutoPropertyAccessor.Global
public sealed class PiShockSerialPayload
{
    public required string cmd { get; set; }
    public required object value { get; set; }
}
public sealed class PiShockSerialOperation
{
    public required int id { get; set; }
    public required string op { get; set; }
    public required int duration { get; set; }
    public required int intensity { get; set; }
}
public sealed class PiShockApiPayload
{
    public required string AgentName { get; set; }
    public required int Duration { get; set; }
    public required int Intensity { get; set; }
    public required int Operation { get; set; }
}
public sealed class OpenShockApiPayload
{
    public required List<OpenShockShock> shocks { get; set; } = [];
    public required string customName { get; set; } = "Blabbermouth";
}
public sealed class OpenShockShock
{
    public required string id { get; set; } = "";
    public required string type { get; set; } = "Vibrate";
    public required int intensity { get; set; }
    public required int duration { get; set; }
    public required bool exclusive { get; set; }
}
public sealed class OpenShockSerialOperation
{
    public required ushort id { get; set; }
    public required string model { get; set; }
    public required string type { get; set; }
    public required byte intensity { get; set; }
    public required ushort durationMs { get; set; }
}