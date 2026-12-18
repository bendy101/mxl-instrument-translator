using System.Diagnostics;
using System.Text;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using MxlTranslator.Core;

namespace MxlTranslator;

public partial class MainWindow : Window
{
    private readonly List<string> _inputs = new();
    private string _lastLog = "";

    public MainWindow()
    {
        InitializeComponent();
        AddFilesBtn.Click += async (_, _) => await AddFiles();
        AddFolderBtn.Click += async (_, _) => await AddFolder();
        RunBtn.Click += async (_, _) => await RunAll();
        ClearBtn.Click += (_, _) => { _inputs.Clear(); RefreshList(); };
        SendToBtn.Click += (_, _) => CreateSendToShortcut();
        OpenTableBtn.Click += (_, _) => OpenTable();
        SaveLogBtn.Click += async (_, _) => await SaveLog();
        SendToBtn.IsVisible = OperatingSystem.IsWindows();

        AddHandler(DragDrop.DragOverEvent, OnDragOver);
        AddHandler(DragDrop.DropEvent, OnDrop);

        Opened += async (_, _) =>
        {
            var paths = Program.StartupArgs.Where(a => !a.StartsWith("-")).Concat(Program.MacOpenedFiles).ToList();
            if (paths.Count > 0)
            {
                AddPaths(paths);
                await RunAll();
            }
        };
    }

    public void AddPaths(IEnumerable<string> paths)
    {
        foreach (var p in paths)
        {
            if (string.IsNullOrWhiteSpace(p)) continue;
            var full = Path.GetFullPath(p);
            if ((File.Exists(full) || Directory.Exists(full)) && !_inputs.Contains(full)) _inputs.Add(full);
        }
        RefreshList();
    }

    private void RefreshList()
    {
        InputList.ItemsSource = null;
        InputList.ItemsSource = _inputs.Select(p => (Directory.Exists(p) ? "[folder] " : "") + p).ToList();
        RunBtn.IsEnabled = _inputs.Count > 0;
    }

    private void OnDragOver(object? sender, DragEventArgs e)
    {
        e.DragEffects = e.Data.Contains(DataFormats.Files) ? DragDropEffects.Copy : DragDropEffects.None;
    }

    private async void OnDrop(object? sender, DragEventArgs e)
    {
        var files = e.Data.GetFiles();
        if (files == null) return;
        AddPaths(files.Select(f => f.TryGetLocalPath() ?? "").Where(p => p.Length > 0));
        await RunAll();
    }

    private async Task AddFiles()
    {
        var res = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Choose MusicXML files",
            AllowMultiple = true,
            FileTypeFilter = new[]
            {
                new FilePickerFileType("MusicXML") { Patterns = new[] { "*.mxl", "*.musicxml", "*.xml" } },
                FilePickerFileTypes.All
            }
        });
        AddPaths(res.Select(f => f.TryGetLocalPath() ?? "").Where(p => p.Length > 0));
    }

    private async Task AddFolder()
    {
        var res = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = "Choose a folder of MusicXML files", AllowMultiple = true });
        AddPaths(res.Select(f => f.TryGetLocalPath() ?? "").Where(p => p.Length > 0));
    }

    private static string? FindTableDir() => Program.TableDirs().FirstOrDefault(d => File.Exists(Path.Combine(d, TableLoader.FileName)));

    private async Task RunAll()
    {
        if (_inputs.Count == 0) return;
        RunBtn.IsEnabled = false;
        StatusText.Text = "Working…";
        var opt = new Options
        {
            IncludeSubfolders = SubfoldersChk.IsChecked == true,
            TranslateDirections = DirectionsChk.IsChecked == true,
            StringsToSections = SectionsChk.IsChecked == true,
        };
        var inputs = _inputs.ToList();
        var (log, ok, err, ens, outputs) = await Task.Run(() =>
        {
            var sb = new StringBuilder();
            int ok = 0, err = 0, ens = 0;
            var outs = new List<string>();
            try
            {
                var table = TableLoader.Load(FindTableDir() ?? Program.ExeDir, out var warn);
                sb.AppendLine($"Translation table: {table.Source}");
                if (warn != null) sb.AppendLine("Warning: " + warn);
                var proc = new Processor(table, opt);
                var skipped = new List<string>();
                var files = proc.CollectInputs(inputs, skipped);
                if (files.Count == 0) sb.AppendLine("No MusicXML files found (.mxl, .musicxml, .xml).");
                foreach (var f in files)
                {
                    var r = proc.ProcessFile(f);
                    sb.AppendLine();
                    sb.AppendLine($"== {Path.GetFileName(f)}");
                    sb.AppendLine($"   {r.Status}" + (r.Output != null ? " → " + r.Output : "") + (r.Error != null ? ": " + r.Error : ""));
                    foreach (var n in r.Notes) sb.AppendLine("   note: " + n);
                    foreach (var c in r.Changes) sb.AppendLine("   " + c);
                    if (r.Error != null) err++; else { ok++; if (r.Output != null) outs.Add(r.Output); }
                    ens += r.EnsembleAdded;
                }
                foreach (var s in skipped) sb.AppendLine("Skipped: " + s);
            }
            catch (Exception ex)
            {
                sb.AppendLine("Error: " + ex.Message);
                err++;
            }
            return (sb.ToString(), ok, err, ens, outs);
        });
        _lastLog = log;
        LogBox.Text = log;
        StatusText.Text = $"Done: {ok} file(s) written, {err} error(s), {ens} string instrument(s) marked as section.";
        RunBtn.IsEnabled = _inputs.Count > 0;
    }

    private async Task SaveLog()
    {
        if (string.IsNullOrEmpty(_lastLog)) { StatusText.Text = "Nothing to save yet."; return; }
        var f = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions { SuggestedFileName = "mxl-translator-log.txt", Title = "Save log" });
        var p = f?.TryGetLocalPath();
        if (p != null) { await File.WriteAllTextAsync(p, _lastLog, new UTF8Encoding(true)); StatusText.Text = "Log saved: " + p; }
    }

    private void OpenTable()
    {
        try
        {
            var dir = FindTableDir();
            string path;
            if (dir == null)
            {
                // write the built-in table next to the exe so it can be edited
                var table = TableLoader.Load(null, out _);
                var target = Program.TableDirs().First();
                path = Path.Combine(target, TableLoader.FileName);
                File.WriteAllText(path, System.Text.Json.JsonSerializer.Serialize(table, TranslationTable.JsonOpts), new UTF8Encoding(false));
            }
            else path = Path.Combine(dir, TableLoader.FileName);
            if (OperatingSystem.IsWindows()) Process.Start(new ProcessStartInfo("notepad.exe", $"\"{path}\"") { UseShellExecute = true });
            else if (OperatingSystem.IsMacOS()) Process.Start("open", new[] { "-t", path });
            else Process.Start("xdg-open", new[] { path });
            StatusText.Text = "Translation table: " + path + " (restart the app after editing)";
        }
        catch (Exception ex) { StatusText.Text = "Could not open the table: " + ex.Message; }
    }

    private void CreateSendToShortcut()
    {
        try
        {
            var exe = Environment.ProcessPath ?? throw new InvalidOperationException("Unknown exe path");
            var sendTo = Environment.GetFolderPath(Environment.SpecialFolder.SendTo);
            Directory.CreateDirectory(sendTo);
            var lnk = Path.Combine(sendTo, "MXL Translator.lnk");
            var shellType = Type.GetTypeFromProgID("WScript.Shell") ?? throw new InvalidOperationException("WScript.Shell not available");
            dynamic shell = Activator.CreateInstance(shellType)!;
            var sc = shell.CreateShortcut(lnk);
            sc.TargetPath = exe;
            sc.Arguments = "";
            sc.WorkingDirectory = Path.GetDirectoryName(exe);
            sc.Description = "Translate MusicXML instrument names to English";
            sc.Save();
            StatusText.Text = "Added to the Send to menu: " + lnk + ". Right-click .mxl files or a folder → Send to → MXL Translator.";
        }
        catch (Exception ex) { StatusText.Text = "Could not create the Send to shortcut: " + ex.Message; }
    }
}
