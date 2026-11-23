using System;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Blabbermouth.Data.Shockers;
using Blabbermouth.Data.Speech;
using Blabbermouth.Util;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Blabbermouth.Data;

public sealed partial class PhraseEntry : ObservableObject
{
    [ObservableProperty] public partial string Phrase { get; set; } = "trigger text";
    [ObservableProperty] public partial OperationSequence Operations { get; set; } = [];
    [ObservableProperty] public partial Activation Activation { get; set; } = Activation.Both;

    [JsonIgnore] public (Regex Begin, Regex Middle, Regex End, Regex Whole, Regex OutputEnd)? Regexes { get; private set; }
    [JsonIgnore] private string _cachedPhrase = "";


    public bool Fits(string words, Activation activation)
    {
        if ((Activation & activation) == 0) return false;
        (Regex Begin, Regex Middle, Regex End, Regex Whole, Regex OutputEnd)? regexes;
        if (_cachedPhrase == Phrase)
        {
            regexes = Regexes;
        }
        else
        {
            if (Phrase.StartsWith('/'))
            {
                try
                {
                    string[] parts = Phrase.Split('/');
                    if (parts.Length < 3)
                    {
                        regexes = null;
                    }
                    else
                    {
                        string pattern = parts[1];
                        RegexOptions options = RegexOptions.FromString(parts[2]);
                        regexes = (
                            new($"^(?:{pattern}) ", options),
                            new($" (?:{pattern}) ", options),
                            new($" (?:{pattern})$", options),
                            new($"^(?:{pattern})$", options),
                            new($" (?:{pattern})\n$", options)
                        );
                    }
                }
                catch (Exception)
                {
                    regexes = null;
                }
            }
            else
            {
                regexes = null;
            }
            Regexes = regexes;
            _cachedPhrase = Phrase;
        }

        if (regexes == null)
        {
            return (words.Contains($" {Phrase} ", StringComparison.CurrentCultureIgnoreCase)
                    || words.StartsWith($"{Phrase} ", StringComparison.CurrentCultureIgnoreCase)
                    || words.EndsWith($" {Phrase}", StringComparison.CurrentCultureIgnoreCase)
                    || words == Phrase);
        }
        else
        {
            return regexes.Value.Begin.IsMatch(words)
                   || regexes.Value.Middle.IsMatch(words)
                   || regexes.Value.End.IsMatch(words)
                   || regexes.Value.Whole.IsMatch(words);
        }
    }
}