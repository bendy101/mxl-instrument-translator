using Avalonia;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using MxlTranslator.Core;

namespace MxlTranslator;

static class Program
{
    public static string[] StartupArgs = Array.Empty<string>();
    public static readonly List<string> MacOpenedFiles = new();

    [STAThread]
    public static int Main(string[] args)
    {
        StartupArgs = args;
        bool cli = args.Any(a => a == "--cli" || a == "-c");
        var paths = args.Where(a => !a.StartsWith("-")).ToList();
        if (cli || (args.Length > 0 && args.Any(a => a is "--help" or "-h" or "--version")))
            return Cli.Run(args);
        if (args.Contains("--silent") && paths.Count > 0)
            return Cli.Run(args.Concat(new[] { "--cli", "--quiet" }).ToArray());

        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
        return 0;
    }

    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .WithInterFont()
            .LogToTrace();

    public static string ExeDir
    {
        get
        {
            var p = Environment.ProcessPath;
            var dir = p != null ? Path.GetDirectoryName(p) : null;
            // macOS .app bundle: look next to the bundle as well
            return dir ?? AppContext.BaseDirectory;
        }
    }

    /// <summary>Folders to look for the external JSON table.</summary>
    public static IEnumerable<string> TableDirs()
    {
        var d = ExeDir;
        yield return d;
        // inside MXL Translator.app/Contents/MacOS -> folder containing the .app
        if (OperatingSystem.IsMacOS() && d.Replace('\\', '/').EndsWith(".app/Contents/MacOS"))
        {
            var up = Path.GetFullPath(Path.Combine(d, "..", "..", ".."));
            yield return up;
        }
        yield return AppContext.BaseDirectory;
    }
}

static class Cli
{
    [DllImport("kernel32.dll")] private static extern bool AttachConsole(int pid);
    [DllImport("kernel32.dll")] private static extern bool AllocConsole();

    public static int Run(string[] args)
    {
        if (OperatingSystem.IsWindows())
        {
            if (!AttachConsole(-1)) { /* no parent console: output goes nowhere unless redirected */ }
        }
        var stdout = Console.Out;
        try
        {
            if (args.Any(a => a is "--help" or "-h"))
            {
                stdout.WriteLine(Help);
                return 0;
            }
            var opt = new Options();
            var paths = new List<string>();
            string? logFile = null;
            bool quiet = args.Contains("--quiet");
            for (int i = 0; i < args.Length; i++)
            {
                var a = args[i];
                switch (a)
                {
                    case "--cli": case "-c": case "--silent": case "--quiet": break;
                    case "--subfolders": case "-r": opt.IncludeSubfolders = true; break;
                    case "--no-directions": opt.TranslateDirections = false; break;
                    case "--no-sections": opt.StringsToSections = false; break;
                    case "--no-overwrite": opt.Overwrite = false; break;
                    case "--log": if (i + 1 < args.Length) logFile = args[++i]; break;
                    case "--out-folder": if (i + 1 < args.Length) opt.OutputFolderName = args[++i]; break;
                    default:
                        if (a.StartsWith("-")) { stdout.WriteLine("Unknown option: " + a); return 2; }
                        paths.Add(a); break;
                }
            }
            if (paths.Count == 0) { stdout.WriteLine(Help); return 2; }

            TranslationTable table;
            string? warn;
            string? dir = Program.TableDirs().FirstOrDefault(d => File.Exists(Path.Combine(d, TableLoader.FileName)));
            table = TableLoader.Load(dir ?? Program.ExeDir, out warn);
            var proc = new Processor(table, opt);
            var skipped = new List<string>();
            var files = proc.CollectInputs(paths, skipped);
            var log = new StringBuilder();
            log.AppendLine($"MXL Translator 1.0.0 - table: {table.Source}");
            if (warn != null) log.AppendLine("Warning: " + warn);
            int ok = 0, err = 0, ens = 0;
            foreach (var f in files)
            {
                var r = proc.ProcessFile(f);
                log.AppendLine();
                log.AppendLine($"== {f}");
                log.AppendLine($"   {r.Status}" + (r.Output != null ? " -> " + r.Output : "") + (r.Error != null ? ": " + r.Error : ""));
                foreach (var n in r.Notes) log.AppendLine("   note: " + n);
                foreach (var c in r.Changes) log.AppendLine("   " + c);
                if (r.Error != null) err++; else ok++;
                ens += r.EnsembleAdded;
            }
            foreach (var s in skipped) log.AppendLine("Skipped: " + s);
            log.AppendLine();
            log.AppendLine($"Done: {ok} file(s) written, {err} error(s), {ens} string instrument(s) marked as section.");
            if (!quiet) stdout.Write(log.ToString());
            if (logFile != null) File.WriteAllText(logFile, log.ToString(), new UTF8Encoding(true));
            return err > 0 ? 1 : 0;
        }
        catch (Exception ex)
        {
            stdout.WriteLine("Error: " + ex);
            return 1;
        }
    }

    public const string Help = @"MXL Translator 1.0.0
Translates MusicXML instrument names to English (for NotePerformer/Dorico) and marks orchestral strings as sections.

Usage:
  ""MXL Translator"" <file-or-folder> [...]            open the window with these files
  ""MXL Translator"" --cli <file-or-folder> [...]     run without a window

Options (CLI):
  --subfolders, -r     also process subfolders of folders
  --no-directions      do not translate instrument-change directions inside the music
  --no-sections        do not add <ensemble/> to string parts
  --no-overwrite       skip files whose translated copy already exists
  --out-folder NAME    output subfolder name (default: translated)
  --log FILE           write the log to FILE
  --quiet              no console output
";
}
