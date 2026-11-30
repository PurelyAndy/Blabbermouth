using System.Reflection;
using Avalonia.Controls;
using DialogHostAvalonia;

namespace Blabbermouth.Views;

public sealed partial class AboutView : UserControl
{
    public DialogHost Host { get; } = null!;

    public AboutView()
    {
        InitializeComponent();
        ApplyVersion();
    }
    public AboutView(DialogHost host)
    {
        Host = host;
        InitializeComponent();
        ApplyVersion();
    }

    private void ApplyVersion()
    {
        string? version = typeof(Program).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?
            .InformationalVersion;
        version = string.IsNullOrEmpty(version) ? "Unknown" : version.Split('+')[0];
        VersionText.Text = $"Version {version}";
    }
}