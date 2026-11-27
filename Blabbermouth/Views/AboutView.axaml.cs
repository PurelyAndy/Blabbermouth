using System.Reflection;
using Avalonia.Controls;
using DialogHostAvalonia;

namespace Blabbermouth.Views;

public sealed partial class AboutView : UserControl
{
    public DialogHost Host { get; }

    public AboutView()
    {
        Host = null!;
        InitializeComponent();
        string? version = typeof(Program).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?
            .InformationalVersion;
        version = string.IsNullOrEmpty(version) ? "Unknown" : version.Split('+')[0];
        VersionText.Text = $"Version {version}";
    }
    public AboutView(DialogHost host) : this()
    {
        Host = host;
    }
}