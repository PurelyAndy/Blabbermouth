using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Collections;
using Avalonia.Controls;
using Avalonia.Platform.Storage;
using Blabbermouth.Core;
using Blabbermouth.Data;
using SoundFlow.Abstracts.Devices;
using SoundFlow.Backends.MiniAudio;
using SoundFlow.Backends.MiniAudio.Devices;
using SoundFlow.Structs;
#pragma warning disable IL2098
#pragma warning disable IL2075

namespace Blabbermouth.Util;

public static class Extensions
{
    extension(string s)
    {
        public string ToPastTense()
        {
            if (s == "Do nothing.") return "Did nothing.";
            return s
                .Replace("shock for", "shocked for")
                .Replace("Shock for", "Shocked for")
                .Replace("vibrate for", "vibrated for")
                .Replace("Vibrate for", "Vibrated for")
                .Replace("beep for", "beeped for")
                .Replace("Beep for", "Beeped for")
                .Replace("play sound", "played sound")
                .Replace("Play sound", "Played sound")
                .Replace("launch application", "launched application")
                .Replace("Launch application", "Launched application")
                .Replace("wait", "waited")
                .Replace("Wait", "Waited");
        }

        public string Plural<T>(T value) where T : INumberBase<T>
        {
            return string.Format(s, value) + (value == T.One ? "" : "s");
        }
    }

    [DynamicDependency("Move(System.Int32,System.Int32)", typeof(ObservableCollection<>))]
    [DynamicDependency("Move(System.Int32,System.Int32)", typeof(AvaloniaList<>))]
    [DynamicDependency("Move(System.Int32,System.Int32)", typeof(IAvaloniaList<>))]
    public static bool TryMove([DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicMethods)] this IList list, int oldIndex, int newIndex)
    {
        try
        {
            MethodInfo? move = list.GetType().GetMethod("Move", [typeof(int), typeof(int)]);
            if (move is null)
                return false;

            move.Invoke(list, [oldIndex, newIndex]);
            return true;
        }
        catch (NotSupportedException) { return false; }
        catch (MissingMemberException) { return false; }
    }

    public static int Mod(this int x, int m)
    {
        return (x % m + m) % m;
    }

    public static AudioCaptureDevice CreateCaptureDevice(this MiniAudioEngine engine, string deviceName, bool isLoopback, AudioFormat format)
    {
        DeviceInfo device = (isLoopback
                ? engine.PlaybackDevices
                : engine.CaptureDevices)
            .FirstOrDefault(d => d.Name == deviceName);

        MiniAudioDeviceConfig config = (MiniAudioDeviceConfig)typeof(MiniAudioEngine)
            .GetMethod("GetDefaultDeviceConfig", BindingFlags.NonPublic | BindingFlags.Static)!.Invoke(null, [])!;
        typeof(DeviceSubConfig).GetProperty("IsLoopback", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(config.Capture, isLoopback);

        return engine.InitializeCaptureDevice(device, format, config);
    }

    public static T Cycle<T>(this T self, bool backward = false) where T : struct, Enum
    {
        T[] values = Enum.GetValues<T>();
        int index = Array.IndexOf(values, self);
        int nextIndex = (index + (backward ? -1 : 1)).Mod(values.Length);
        return values[nextIndex];
    }

    public static IEnumerable<TResult> OfType<TSource, TResult>(this IEnumerable<TSource> source) where TSource : IUnion
    {
        foreach (TSource item in source)
        {
            if (item.Value is TResult result)
            {
                yield return result;
            }
        }
    }

    extension(RegexOptions)
    {
        public static RegexOptions FromString(string options)
        {
            RegexOptions result = RegexOptions.None;
            foreach (char c in options)
            {
                switch (c)
                {
                    case 'i':
                        result |= RegexOptions.IgnoreCase;
                        break;
                    case 'm':
                        result |= RegexOptions.Multiline;
                        break;
                    case 'n':
                        result |= RegexOptions.ExplicitCapture;
                        break;
                    case 's':
                        result |= RegexOptions.Singleline;
                        break;
                    case 'x':
                        result |= RegexOptions.IgnorePatternWhitespace;
                        break;
                    default:
                        throw new ArgumentException($"Invalid regex option: {c}");
                }
            }
            return result;
        }
    }

    extension(Visual visual)
    {
        public async Task<IReadOnlyList<IStorageFile>?> PickFileAsync(bool multiple = false,
            IReadOnlyList<FilePickerFileType>? filter = null)
        {
            IReadOnlyList<IStorageItem>? result = await visual.PickItemAsync(false, multiple, filter);
            return result?.Cast<IStorageFile>().ToList();
        }

        public async Task<IReadOnlyList<IStorageFolder>?> PickFolderAsync(bool multiple = false,
            IReadOnlyList<FilePickerFileType>? filter = null)
        {
            IReadOnlyList<IStorageItem>? result = await visual.PickItemAsync(true, multiple, filter);
            return result?.Cast<IStorageFolder>().ToList();
        }

        public async Task<IReadOnlyList<IStorageItem>?> PickItemAsync(bool folder = false,
            bool multiple = false,
            IReadOnlyList<FilePickerFileType>? filter = null)
        {
            var tl = TopLevel.GetTopLevel(visual);

            if (tl is null)
                return null;

            IStorageProvider storageProvider = tl.StorageProvider;

            string lastLocation = Settings.LastLocation;
            IStorageFolder? startLocation = null;
            if (!string.IsNullOrWhiteSpace(lastLocation))
            {
                startLocation = await storageProvider.TryGetFolderFromPathAsync(lastLocation);
            }

            IReadOnlyList<IStorageItem> items = folder
                ? await storageProvider.OpenFolderPickerAsync(new()
                {
                    AllowMultiple = multiple,
                    SuggestedStartLocation = startLocation,
                })
                : await storageProvider.OpenFilePickerAsync(new()
                {
                    AllowMultiple = multiple,
                    SuggestedStartLocation = startLocation,
                    FileTypeFilter = filter,
                });

            if (items.Count > 0)
            {
                Settings.LastLocation = Path.GetDirectoryName(items[0].Path.LocalPath);
            }

            return items;
        }
    }
}