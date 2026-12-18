using Avalonia.Platform.Storage;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Platform;

namespace MxlTranslator;

public partial class App : Application
{
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            // macOS: files opened/dropped on the Dock icon or opened via "Open with"
            if (this.TryGetFeature<IActivatableLifetime>() is { } activatable)
            {
                activatable.Activated += (_, e) =>
                {
                    if (e is FileActivatedEventArgs fa)
                    {
                        var paths = fa.Files.Select(f => f.TryGetLocalPath() ?? "").Where(p => p.Length > 0).ToList();
                        if (desktop.MainWindow is MainWindow mw) mw.AddPaths(paths);
                        else Program.MacOpenedFiles.AddRange(paths);
                    }
                };
            }
            desktop.MainWindow = new MainWindow();
        }

        base.OnFrameworkInitializationCompleted();
    }
}
