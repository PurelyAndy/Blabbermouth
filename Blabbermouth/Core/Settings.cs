using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using System.Threading;
using Blabbermouth.Attributes;
using Blabbermouth.Data;
using Blabbermouth.Data.Shockers;
using Blabbermouth.Data.Speech;

namespace Blabbermouth.Core;

public static partial class Settings
{
    private const string SettingsPath = "settings.csv";
    private static List<string> _lines;
    private static readonly Lock Lock = new();

    [InitialValue<int>(3)]
    public static partial int Version { get; set; }
    [UseDefaultConstructorIfNull]
    public static partial List<Shocker> Shockers { get; set; }
    public static partial string SerialPortPiShock { get; set; }
    public static partial string SerialPortOpenShock { get; set; }
    public static partial SttKind Mode { get; set; }
    [InitialValue("Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)")]
    [NullValue("Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)")]
    public static partial string LastLocation { get; set; }
    public static partial string MicDevice { get; set; }
    public static partial string SpeakerDevice { get; set; }
    public static partial bool UseMic { get; set; }
    public static partial bool UseSpeaker { get; set; }
    public static partial List<PhraseEntry> LastPhrases { get; set; }
    public static partial string LastModel { get; set; }
    public static partial bool LastModelWasCustom { get; set; }
    [InitialValue<bool>(true)]
    public static partial bool AllowMultiplePhrases { get; set; }
    public static partial bool AllowMultipleOfSamePhrase { get; set; }
    [InitialValue<bool>(true)]
    public static partial bool DetectBeforeDoneTalking { get; set; }
    [InitialValue<string>("https://api.openshock.app/2/shockers/control")]
    public static partial string OpenShockApiUrl { get; set; }
    [InitialValue<NextSequenceMode>(NextSequenceMode.Interrupt)]
    public static partial NextSequenceMode NextSequenceMode { get; set; }


    public static T Set<T>(string setting, T value)
    {
        lock (Lock)
        {
            Type type = typeof(T);

            string str;
            if (type.IsEnum) str = value!.ToString()!;
            else if (MaySerialize(type, out JsonTypeInfo? typeInfo)) str = JsonSerializer.Serialize(value, typeInfo);
            else str = value!.ToString()!;

            _lines.RemoveAll(line => line.StartsWith(setting + ","));
            _lines.Add(setting + ',' + str);
            File.WriteAllLines(SettingsPath, _lines);
            return value;
        }
    }

    public static T? Get<T>(string setting, T? @default = default)
    {
        lock (Lock)
        {
            foreach (string line in _lines)
            {
                if (!line.StartsWith(setting + ",")) continue;

                string[] split = line.Split(',', 2);
                Type type = typeof(T);

                if (string.IsNullOrEmpty(split[1]))
                {
                    return type == typeof(string) ? (T)(object)"" : @default;
                }

                object value;
                if (type.IsEnum)
                {
                    value = Enum.Parse(type, split[1]);
                }
                else if (MaySerialize(type, out JsonTypeInfo? typeInfo))
                {
                    value = JsonSerializer.Deserialize(split[1], typeInfo)!;
                }
                else
                {
                    value = Convert.ChangeType(split[1], type);
                }

                return (T)value;
            }
            return default;
        }
    }

    private static void Remove(string setting)
    {
        lock (Lock)
        {
            if (_lines.RemoveAll(line => line.StartsWith(setting + ",")) > 0)
            {
                File.WriteAllLines(SettingsPath, _lines);
            }
        }
    }

    private static bool Has(string setting)
    {
        lock (Lock)
        {
            return _lines.Any(line => line.StartsWith(setting + ","));
        }
    }

    private static bool MaySerialize(Type type, [NotNullWhen(true)] out JsonTypeInfo? typeInfo) =>
        ((type.FullName!.StartsWith("Blabbermouth") || type.FullName!.StartsWith("System.Collections.Generic.List"))
         && ((typeInfo = JsonContext.Default.GetTypeInfo(type)) is not null)) || (typeInfo = null) is not null;

    static Settings()
    {
        if (!File.Exists(SettingsPath))
        {
            File.Create(SettingsPath).Close();
            _lines = [];
        }
        else
        {
            _lines = File.ReadAllLines(SettingsPath).ToList();
            Update();
        }

        ApplyInitialValues();
    }

    private static void Update()
    {
        lock (Lock)
        {
            Version0To1();
            Version1To2();
            Version2To3();
        }
    }

    private static void Version0To1()
    {
        if (_lines.Any(l => l.StartsWith("version,"))) return;
        if (!_lines.Any(l => l.Split(',').Length > 1 && l.Split(',', 3).Length < 3)) return;

        _lines = _lines.Select(line =>
        {
            string[] split = line.Split(',', 3);
            if (split.Length < 3)
                return line;
            return split[0] + "," + split[2];
        }).ToList();

        Set("version", 1);
    }

    private static void Version1To2()
    {
        if (Get<int>("version") >= 2) return;

        string? shareCode = Get<string>("shareCode");
        string? apiKey = Get<string>("apiKey");
        string? shockerId = Get<string>("shockerId");
        bool usingSerial = Get<bool>("usingSerial") && !string.IsNullOrEmpty(shockerId) && OperatingSystem.IsWindows();

        List<Shocker> shockers;
        if (!usingSerial && (string.IsNullOrEmpty(shareCode) || string.IsNullOrEmpty(apiKey)))
        {
            shockers = [];
        }
        else
        {
            shockers =
            [
                usingSerial
                    ? new() { ShockerID = shockerId, HubKind = HubKind.PiShock, IsSerial = usingSerial }
                    : new() { ShareCode = shareCode, ApiKey = apiKey, HubKind = HubKind.PiShock, IsSerial = usingSerial }
            ];
        }

        string shockersJson = JsonSerializer.Serialize(shockers, JsonContext.Default.ListShocker);
        Set("shockers", shockersJson);
        Remove("username");
        Remove("shareCode");
        Remove("apiKey");
        Remove("shockerId");
        Remove("usingSerial");

        Set("version", 2);
    }

    private static void Version2To3()
    {
        if (Get<int>("version") >= 3) return;

        Shockers = Shockers; // re-saves them with HubKind = PiShock and Model = CaiXianlin
        DetectBeforeDoneTalking = true;
        SerialPortPiShock = Get<string>("serialPort") ?? "";

        Set("version", 3);
    }
}