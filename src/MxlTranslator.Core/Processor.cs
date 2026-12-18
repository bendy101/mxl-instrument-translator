using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace MxlTranslator.Core;

public sealed class Options
{
    public bool IncludeSubfolders { get; set; }
    public bool TranslateDirections { get; set; } = true;
    public bool StringsToSections { get; set; } = true;
    public bool Overwrite { get; set; } = true;
    public string OutputFolderName { get; set; } = "translated";
}

public sealed class FileResult
{
    public string Source { get; set; } = "";
    public string? Output { get; set; }
    public string Status { get; set; } = "";
    public List<string> Changes { get; } = new();
    public List<string> Notes { get; } = new();
    public int EnsembleAdded { get; set; }
    public string? Error { get; set; }
}

public static class TableLoader
{
    public const string FileName = "instrument-translations.json";

    public static TranslationTable Load(string? exeDir, out string? warning)
    {
        warning = null;
        if (exeDir != null)
        {
            var p = Path.Combine(exeDir, FileName);
            if (File.Exists(p))
            {
                try { return TranslationTable.Parse(File.ReadAllText(p, Encoding.UTF8), p); }
                catch (Exception ex) { warning = $"Could not read {p} ({ex.Message}); using the built-in table."; }
            }
        }
        var asm = typeof(TableLoader).Assembly;
        foreach (var a in AppDomain.CurrentDomain.GetAssemblies())
        {
            using var s = a.GetManifestResourceStream(FileName);
            if (s != null)
            {
                using var r = new StreamReader(s, Encoding.UTF8);
                return TranslationTable.Parse(r.ReadToEnd(), "built-in");
            }
        }
        throw new InvalidOperationException("No translation table found.");
    }
}

public sealed class Processor
{
    private readonly TranslationTable _table;
    private readonly NameTranslator _names;
    private readonly Options _opt;
    private readonly List<Regex> _titlePatterns;

    public Processor(TranslationTable table, Options opt)
    {
        _table = table;
        _names = new NameTranslator(table);
        _opt = opt;
        _titlePatterns = table.SoloTitlePatterns.Select(p => new Regex(p, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)).ToList();
    }

    public TranslationTable Table => _table;

    private static readonly HashSet<string> Exts = new(StringComparer.OrdinalIgnoreCase) { ".mxl", ".musicxml", ".xml" };

    /// <summary>Expand input paths (files or folders) into MusicXML files.</summary>
    public List<string> CollectInputs(IEnumerable<string> paths, List<string> skipped)
    {
        var files = new List<string>();
        foreach (var raw in paths)
        {
            var p = raw.TrimEnd('/', '\\');
            if (Directory.Exists(p))
            {
                var opt = _opt.IncludeSubfolders ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly;
                foreach (var f in Directory.EnumerateFiles(p, "*", opt).OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
                {
                    // skip files already inside an output folder
                    var rel = Path.GetRelativePath(p, f);
                    var dirs = rel.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                    if (dirs.Take(dirs.Length - 1).Any(d => string.Equals(d, _opt.OutputFolderName, StringComparison.OrdinalIgnoreCase))) continue;
                    if (IsCandidate(f)) files.Add(Path.GetFullPath(f));
                }
            }
            else if (File.Exists(p))
            {
                if (IsCandidate(p)) files.Add(Path.GetFullPath(p));
                else skipped.Add($"{p}: not a MusicXML file (.mxl, .musicxml, .xml)");
            }
            else skipped.Add($"{p}: not found");
        }
        return files.Distinct().ToList();
    }

    private static bool IsCandidate(string f)
    {
        var ext = Path.GetExtension(f);
        if (!Exts.Contains(ext)) return false;
        if (ext.Equals(".xml", StringComparison.OrdinalIgnoreCase))
        {
            // only plain MusicXML .xml files
            try
            {
                using var fs = File.OpenRead(f);
                var buf = new byte[4096];
                int n = fs.Read(buf, 0, buf.Length);
                var head = Encoding.UTF8.GetString(buf, 0, n);
                return head.Contains("<score-partwise") || head.Contains("<score-timewise");
            }
            catch { return false; }
        }
        return true;
    }

    public FileResult ProcessFile(string path)
    {
        var res = new FileResult { Source = path };
        try
        {
            var dir = Path.GetDirectoryName(path)!;
            var outDir = Path.Combine(dir, _opt.OutputFolderName);
            var outPath = Path.Combine(outDir, Path.GetFileName(path));
            if (File.Exists(outPath) && !_opt.Overwrite)
            {
                res.Status = "skipped (output exists)";
                res.Output = outPath;
                return res;
            }
            var fileName = Path.GetFileNameWithoutExtension(path);
            byte[] output;
            if (IsZip(path))
                output = ProcessMxl(path, fileName, res);
            else
            {
                var bytes = File.ReadAllBytes(path);
                var xml = DecodeXml(bytes, out var enc, out var bom);
                var newXml = ProcessXml(xml, fileName, res);
                output = EncodeXml(newXml, enc, bom);
            }
            Directory.CreateDirectory(outDir);
            var tmp = outPath + ".tmp";
            File.WriteAllBytes(tmp, output);
            File.Move(tmp, outPath, true);
            res.Output = outPath;
            res.Status = res.Changes.Count == 0 ? "copied (no changes needed)" : "translated";
        }
        catch (Exception ex)
        {
            res.Status = "error";
            res.Error = ex.Message;
        }
        return res;
    }

    private static bool IsZip(string path)
    {
        using var fs = File.OpenRead(path);
        var b = new byte[4];
        int n = fs.Read(b, 0, 4);
        return n >= 2 && b[0] == 'P' && b[1] == 'K';
    }

    private static string DecodeXml(byte[] bytes, out Encoding enc, out bool bom)
    {
        bom = false;
        if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF) { enc = new UTF8Encoding(false); bom = true; return enc.GetString(bytes, 3, bytes.Length - 3); }
        if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE) { enc = Encoding.Unicode; bom = true; return enc.GetString(bytes, 2, bytes.Length - 2); }
        if (bytes.Length >= 2 && bytes[0] == 0xFE && bytes[1] == 0xFF) { enc = Encoding.BigEndianUnicode; bom = true; return enc.GetString(bytes, 2, bytes.Length - 2); }
        var probe = Encoding.ASCII.GetString(bytes, 0, Math.Min(bytes.Length, 200));
        var m = Regex.Match(probe, "encoding=[\"']([^\"']+)[\"']", RegexOptions.IgnoreCase);
        if (m.Success && !m.Groups[1].Value.Equals("utf-8", StringComparison.OrdinalIgnoreCase))
        {
            try { enc = Encoding.GetEncoding(m.Groups[1].Value); return enc.GetString(bytes); } catch { }
        }
        enc = new UTF8Encoding(false);
        return enc.GetString(bytes);
    }

    private static byte[] EncodeXml(string xml, Encoding enc, bool bom)
    {
        var body = enc.GetBytes(xml);
        if (!bom) return body;
        var pre = enc.GetPreamble();
        var all = new byte[pre.Length + body.Length];
        Buffer.BlockCopy(pre, 0, all, 0, pre.Length);
        Buffer.BlockCopy(body, 0, all, pre.Length, body.Length);
        return all;
    }

    private byte[] ProcessMxl(string path, string fileName, FileResult res)
    {
        using var zin = ZipFile.OpenRead(path);
        string? root = null;
        var container = zin.GetEntry("META-INF/container.xml");
        if (container != null)
        {
            using var s = container.Open();
            var doc = XDocument.Load(s);
            root = doc.Descendants().Where(e => e.Name.LocalName == "rootfile")
                .Select(e => (string?)e.Attribute("full-path")).FirstOrDefault(p => !string.IsNullOrEmpty(p));
        }
        if (root == null)
            root = zin.Entries.Where(e => !e.FullName.StartsWith("META-INF/", StringComparison.OrdinalIgnoreCase)
                                          && (e.FullName.EndsWith(".xml", StringComparison.OrdinalIgnoreCase) || e.FullName.EndsWith(".musicxml", StringComparison.OrdinalIgnoreCase)))
                              .Select(e => e.FullName).FirstOrDefault();
        if (root == null) throw new InvalidDataException("No MusicXML root file found in the .mxl archive.");

        var ms = new MemoryStream();
        using (var zout = new ZipArchive(ms, ZipArchiveMode.Create, true))
        {
            var entries = zin.Entries.ToList();
            var mime = entries.FirstOrDefault(e => e.FullName == "mimetype");
            var ordered = new List<ZipArchiveEntry>();
            if (mime != null) ordered.Add(mime);
            ordered.AddRange(entries.Where(e => e != mime && !e.FullName.EndsWith("/")));
            foreach (var e in ordered)
            {
                byte[] data;
                using (var s = e.Open()) { using var m2 = new MemoryStream(); s.CopyTo(m2); data = m2.ToArray(); }
                if (e.FullName == root || (root == null))
                {
                    var xml = DecodeXml(data, out var enc, out var bom);
                    if (!xml.Contains("<score-partwise") && !xml.Contains("<score-timewise"))
                        throw new InvalidDataException($"Root file '{root}' is not a MusicXML score.");
                    data = EncodeXml(ProcessXml(xml, fileName, res), enc, bom);
                }
                var level = e.FullName == "mimetype" ? CompressionLevel.NoCompression : CompressionLevel.Optimal;
                var ne = zout.CreateEntry(e.FullName, level);
                ne.LastWriteTime = e.LastWriteTime;
                using var os = ne.Open();
                os.Write(data, 0, data.Length);
            }
        }
        return ms.ToArray();
    }

    // ---------------- XML processing ----------------

    private static readonly Regex PartListRx = new(@"<part-list\b[^>]*>(.*?)</part-list\s*>", RegexOptions.Singleline | RegexOptions.Compiled);
    private static readonly Regex ScorePartRx = new(@"<score-part\b([^>]*)>(.*?)</score-part\s*>", RegexOptions.Singleline | RegexOptions.Compiled);
    private static readonly Regex ScoreInstrRx = new(@"<score-instrument\b[^>]*?(/>|>(.*?)</score-instrument\s*>)", RegexOptions.Singleline | RegexOptions.Compiled);

    private static string? ElemText(string block, string tag)
    {
        var m = Regex.Match(block, @"<" + tag + @"(?:\s[^>]*)?>(.*?)</" + tag + @"\s*>", RegexOptions.Singleline);
        return m.Success ? Unescape(m.Groups[1].Value) : null;
    }

    private static string Unescape(string s)
    {
        if (!s.Contains('&')) return s;
        try { return System.Net.WebUtility.HtmlDecode(DecodeNumeric(s)); } catch { return s; }
    }

    private static string DecodeNumeric(string s) => s; // HtmlDecode handles numeric refs

    private static string Escape(string s) => s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");

    /// <summary>Replace the text content of the first element <tag> in block. Returns new block.</summary>
    private static string SetElemText(string block, string tag, string newText, out bool found)
    {
        var rx = new Regex(@"(<" + tag + @"(?:\s[^>]*)?>)(.*?)(</" + tag + @"\s*>)", RegexOptions.Singleline);
        var m = rx.Match(block);
        found = m.Success;
        if (!m.Success) return block;
        return block[..m.Groups[2].Index] + Escape(newText) + block[(m.Groups[2].Index + m.Groups[2].Length)..];
    }

    private sealed class PartInfo
    {
        public string Id = "";
        public string Block = "";
        public int Start, Length;
        public string PartName = "";
        public string PartAbbr = "";
        public List<InstrInfo> Instrs = new();
        public bool IsString;
        public bool SoloByName;
        public bool Section;
    }

    private sealed class InstrInfo
    {
        public string Name = "";
        public string? Sound;
        public bool IsString;
        public bool HasEnsemble;
        public bool HasSolo;
    }

    public string ProcessXml(string xml, string fileName, FileResult res)
    {
        // validate well-formedness first
        try { XDocument.Parse(xml, LoadOptions.PreserveWhitespace); }
        catch (XmlException ex) { throw new InvalidDataException("XML is not well-formed: " + ex.Message); }

        var plm = PartListRx.Match(xml);
        if (!plm.Success) { res.Notes.Add("No <part-list> found."); return xml; }

        // ---- title / solo-score detection ----
        string? soloReason = null;
        if (_opt.StringsToSections)
        {
            var titles = new List<(string Where, string Text)>();
            foreach (Match m in Regex.Matches(xml, @"<(work-title|movement-title)(?:\s[^>]*)?>(.*?)</\1\s*>", RegexOptions.Singleline))
                titles.Add((m.Groups[1].Value, Unescape(m.Groups[2].Value)));
            foreach (Match cm in Regex.Matches(xml, @"<credit\b[^>]*>(.*?)</credit\s*>", RegexOptions.Singleline))
            {
                var body = cm.Groups[1].Value;
                var types = Regex.Matches(body, @"<credit-type(?:\s[^>]*)?>(.*?)</credit-type\s*>", RegexOptions.Singleline).Select(x => x.Groups[1].Value.Trim().ToLowerInvariant()).ToList();
                bool isTitle = types.Count == 0 || types.Contains("title") || types.Contains("subtitle");
                if (!isTitle) continue;
                foreach (Match w in Regex.Matches(body, @"<credit-words(?:\s[^>]*)?>(.*?)</credit-words\s*>", RegexOptions.Singleline))
                {
                    var txt = Unescape(w.Groups[1].Value);
                    if (txt.Contains('\u00A9') || txt.Contains("(c)", StringComparison.OrdinalIgnoreCase) && txt.Length > 40) continue;
                    titles.Add(("credit", txt));
                }
            }
            titles.Add(("filename", fileName.Replace('-', ' ').Replace('_', ' ')));
            foreach (var (where, text) in titles)
            {
                var n = TextNorm.N(text);
                // "Solo Cello, Oboe & String Orchestra" describes a soloist WITH orchestra: the strings are sections
                bool withOrchestra = Regex.IsMatch(n, @"(orchestra|orchestre|orchester|orkest|orkester|orkester|orkiestra|orkestr)");
                foreach (var rx in _titlePatterns)
                {
                    var mm = rx.Match(n);
                    if (!mm.Success) continue;
                    if (withOrchestra && !mm.Value.Contains("quartet") && !mm.Value.Contains("quartett") && !mm.Value.Contains("kwartet") && !mm.Value.Contains("kvartet"))
                        continue;
                    soloReason = $"{where} \"{text.Trim()}\" contains \"{mm.Value}\"";
                    break;
                }
                if (soloReason != null) break;
            }
        }

        // ---- parse parts ----
        var plInner = plm.Groups[1];
        var parts = new List<PartInfo>();
        foreach (Match pm in ScorePartRx.Matches(plInner.Value))
        {
            var p = new PartInfo { Block = pm.Value, Start = plInner.Index + pm.Index, Length = pm.Length };
            var idm = Regex.Match(pm.Groups[1].Value, @"\bid\s*=\s*[""']([^""']*)[""']");
            p.Id = idm.Success ? idm.Groups[1].Value : "";
            p.PartName = ElemText(pm.Value, "part-name") ?? "";
            p.PartAbbr = ElemText(pm.Value, "part-abbreviation") ?? "";
            foreach (Match sm in ScoreInstrRx.Matches(pm.Value))
            {
                var body = sm.Groups[2].Success ? sm.Groups[2].Value : "";
                var ii = new InstrInfo
                {
                    Name = ElemText(body, "instrument-name") ?? "",
                    Sound = ElemText(body, "instrument-sound"),
                    HasEnsemble = Regex.IsMatch(body, @"<ensemble\b"),
                    HasSolo = Regex.IsMatch(body, @"<solo\b"),
                };
                p.Instrs.Add(ii);
            }
            parts.Add(p);
        }

        // ---- translate names ----
        var sb = new StringBuilder(xml);
        // we'll rebuild part-list from parts
        var newBlocks = new Dictionary<PartInfo, string>();
        foreach (var p in parts)
        {
            var ctx = BuildContext(p, parts);
            var block = p.Block;
            block = TranslateSimpleElements(block, ctx, p, res);
            newBlocks[p] = block;
        }

        // ---- string detection (after translation) ----
        foreach (var p in parts)
        {
            var block = newBlocks[p];
            p.PartName = ElemText(block, "part-name") ?? "";
            p.PartAbbr = ElemText(block, "part-abbreviation") ?? "";
            p.Instrs.Clear();
            foreach (Match sm in ScoreInstrRx.Matches(block))
            {
                var body = sm.Groups[2].Success ? sm.Groups[2].Value : "";
                var ii = new InstrInfo
                {
                    Name = ElemText(body, "instrument-name") ?? "",
                    Sound = ElemText(body, "instrument-sound"),
                    HasEnsemble = Regex.IsMatch(body, @"<ensemble\b"),
                    HasSolo = Regex.IsMatch(body, @"<solo\b"),
                };
                ii.IsString = IsStringInstrument(ii.Name, ii.Sound, p.PartName);
                p.Instrs.Add(ii);
            }
            p.IsString = p.Instrs.Any(i => i.IsString) || (p.Instrs.Count == 0 && IsStringName(p.PartName));
            p.SoloByName = IsSoloPartName(p.PartName) || IsSoloPartName(p.PartAbbr) || p.Instrs.Any(i => i.HasSolo);
        }

        if (_opt.StringsToSections)
        {
            if (soloReason != null)
            {
                res.Notes.Add($"Strings kept solo: {soloReason}.");
            }
            else
            {
                foreach (var p in parts)
                {
                    if (!p.IsString) continue;
                    if (p.SoloByName)
                    {
                        res.Notes.Add($"Kept solo: {p.Id} \"{OneLine(p.PartName)}\" (part name says solo).");
                        continue;
                    }
                    p.Section = true;
                    var block = newBlocks[p];
                    block = MakeSection(block, p, res);
                    newBlocks[p] = block;
                }
            }
        }

        // reassemble part-list (replace from the end)
        var newXml = xml;
        foreach (var p in parts.OrderByDescending(p => p.Start))
            newXml = newXml[..p.Start] + newBlocks[p] + newXml[(p.Start + p.Length)..];

        // group names
        newXml = TranslateGroups(newXml, res);

        // directions
        if (_opt.TranslateDirections)
            newXml = TranslateDirections(newXml, res);

        return newXml;
    }

    private static readonly Regex VoiceWords = new(@"(?<![a-z])(soprano|sopranos|soprani|tenor|tenors|tenore|tenori|contralto|mezzo|baritone|baritono|bass|basso|choir|chorus|coro|chor|choeur|voice|voices|voce|alto i|alto ii)(?![a-z])", RegexOptions.Compiled);

    private PartContext BuildContext(PartInfo p, List<PartInfo> all)
    {
        var ctx = new PartContext { PartName = p.PartName, PartAbbr = p.PartAbbr };
        var sounds = p.Instrs.Where(i => !string.IsNullOrEmpty(i.Sound)).Select(i => i.Sound!).ToList();
        ctx.Sounds = sounds;
        var names = TextNorm.N(p.PartName + " " + string.Join(" ", p.Instrs.Select(i => i.Name)));
        if (sounds.Count > 0)
        {
            ctx.Vocal = sounds.Any(s => s.StartsWith("voice", StringComparison.OrdinalIgnoreCase) || s.StartsWith("choir", StringComparison.OrdinalIgnoreCase));
            ctx.Strings = sounds.Any(s => s.StartsWith("strings", StringComparison.OrdinalIgnoreCase));
            return ctx;
        }
        if (VoiceWords.IsMatch(names) && !names.Contains("bass clarinet") && !names.Contains("bass drum")) { ctx.Vocal = true; return ctx; }
        if (IsStringName(names)) { ctx.Strings = true; return ctx; }
        // singular "Alto": look at neighbouring parts
        int idx = all.IndexOf(p);
        int voiceN = 0, stringN = 0;
        for (int d = -3; d <= 3; d++)
        {
            int j = idx + d;
            if (d == 0 || j < 0 || j >= all.Count) continue;
            var q = all[j];
            var qn = TextNorm.N(q.PartName + " " + string.Join(" ", q.Instrs.Select(i => i.Name)));
            var qs = q.Instrs.Where(i => !string.IsNullOrEmpty(i.Sound)).Select(i => i.Sound!).ToList();
            if (qs.Any(s => s.StartsWith("voice") || s.StartsWith("choir")) || (VoiceWords.IsMatch(qn) && !qn.Contains("bass clarinet") && !qn.Contains("bass drum"))) voiceN++;
            if (qs.Any(s => s.StartsWith("strings")) || IsStringName(qn)) stringN++;
        }
        if (voiceN > 0) ctx.Vocal = true;
        else if (stringN > 0) ctx.Strings = true;
        else ctx.Vocal = true; // default: "Alto" on its own is a voice
        return ctx;
    }

    private static string OneLine(string s) => Regex.Replace(s, @"\s+", " ").Trim();

    private static readonly string[] NameTags = { "part-name", "part-abbreviation", "instrument-name", "instrument-abbreviation" };

    private string TranslateSimpleElements(string block, PartContext ctx, PartInfo p, FileResult res)
    {
        foreach (var tag in NameTags)
        {
            bool isAbbr = tag.EndsWith("abbreviation");
            var rx = new Regex(@"(<" + tag + @"(?:\s[^>]*)?>)([^<]*)(</" + tag + @"\s*>)");
            block = rx.Replace(block, m =>
            {
                var raw = Unescape(m.Groups[2].Value);
                var r = _names.Translate(raw, isAbbr, ctx);
                if (r.Text != raw)
                    res.Changes.Add($"{p.Id} {tag}: \"{OneLine(raw)}\" \u2192 \"{OneLine(r.Text)}\"");
                return m.Groups[1].Value + Escape(r.Text) + m.Groups[3].Value;
            });
        }
        // display texts
        foreach (var dtag in new[] { "part-name-display", "part-abbreviation-display" })
        {
            bool isAbbr = dtag.Contains("abbreviation");
            var drx = new Regex(@"<" + dtag + @"\b[^>]*>.*?</" + dtag + @"\s*>", RegexOptions.Singleline);
            block = drx.Replace(block, dm =>
            {
                return Regex.Replace(dm.Value, @"(<display-text(?:\s[^>]*)?>)([^<]*)(</display-text\s*>)", m =>
                {
                    var raw = Unescape(m.Groups[2].Value);
                    var r = _names.Translate(raw, isAbbr, ctx);
                    if (r.Text != raw)
                        res.Changes.Add($"{p.Id} {dtag}/display-text: \"{OneLine(raw)}\" \u2192 \"{OneLine(r.Text)}\"");
                    return m.Groups[1].Value + Escape(r.Text) + m.Groups[3].Value;
                });
            });
        }
        return block;
    }

    private string TranslateGroups(string xml, FileResult res)
    {
        foreach (var tag in new[] { "group-name", "group-abbreviation" })
        {
            bool isAbbr = tag.EndsWith("abbreviation");
            xml = Regex.Replace(xml, @"(<" + tag + @"(?:\s[^>]*)?>)([^<]*)(</" + tag + @"\s*>)", m =>
            {
                var raw = Unescape(m.Groups[2].Value);
                var r = _names.Translate(raw, isAbbr, null);
                if (r.Text != raw) res.Changes.Add($"{tag}: \"{OneLine(raw)}\" \u2192 \"{OneLine(r.Text)}\"");
                return m.Groups[1].Value + Escape(r.Text) + m.Groups[3].Value;
            });
        }
        return xml;
    }

    private string TranslateDirections(string xml, FileResult res)
    {
        int count = 0;
        xml = Regex.Replace(xml, @"(<words(?:\s[^>]*)?>)([^<]*)(</words\s*>)", m =>
        {
            var raw = Unescape(m.Groups[2].Value);
            var t = raw.Trim();
            if (t.Length == 0 || t.Length > 60) return m.Value;
            var r = _names.TranslateDirection(raw);
            if (r == null || r == raw) return m.Value;
            count++;
            if (count <= 50) res.Changes.Add($"direction: \"{OneLine(raw)}\" \u2192 \"{OneLine(r)}\"");
            return m.Groups[1].Value + Escape(r) + m.Groups[3].Value;
        });
        return xml;
    }

    // ---------- strings ----------

    private static readonly string[] NotStrings = { "contrabassoon", "contra-bassoon", "bass drum", "bass trombone", "bass guitar", "bass clarinet",
        "bass trumpet", "bass saxophone", "bass flute", "bass oboe", "bass tuba", "electric bass", "synth", "bassoon" };

    private static bool IsStringName(string name)
    {
        var n = TextNorm.N(name);
        if (n.Length == 0) return false;
        if (NotStrings.Any(x => n.Contains(x))) return false;
        if (n.Contains("choir") || n.Contains("voice") || n.Contains("vocal")) return false;
        return n.Contains("violin") || n.Contains("viola") || n.Contains("cello") || n.Contains("contrabass") || n.Contains("double bass")
               || Regex.IsMatch(n, @"\bstrings?\b");
    }

    private static bool IsStringInstrument(string instrName, string? sound, string partName)
    {
        if (!string.IsNullOrEmpty(sound))
        {
            if (sound.StartsWith("strings.", StringComparison.OrdinalIgnoreCase))
            {
                // strings.group is used for string sections; exclude if name clearly non-string
                return !NotStrings.Any(x => TextNorm.N(instrName).Contains(x)) || sound.StartsWith("strings.group");
            }
            return false;
        }
        if (IsStringName(instrName)) return true;
        if (string.IsNullOrWhiteSpace(instrName) || Regex.IsMatch(instrName, @"^Instrument \d+$")) return IsStringName(partName);
        return false;
    }

    private bool IsSoloPartName(string name)
    {
        var n = TextNorm.N(name);
        if (n.Length == 0) return false;
        foreach (var w in _table.SoloPartWords)
            if (Regex.IsMatch(n, @"(?<![a-z])" + Regex.Escape(TextNorm.N(w)) + @"(?![a-z])")) return true;
        return false;
    }

    private static readonly (string From, string To)[] Pluralise =
    {
        ("Violin", "Violins"), ("Viola", "Violas"), ("Violoncello", "Violoncellos"), ("Cello", "Cellos"),
        ("Contrabass", "Contrabasses"), ("Double Bass", "Double Basses"),
    };

    private static string? PluralForm(string text)
    {
        var t = text.Trim();
        foreach (var (f, to) in Pluralise)
            if (string.Equals(t, f, StringComparison.Ordinal)) return text.Replace(f, to);
        return null;
    }

    private string MakeSection(string block, PartInfo p, FileResult res)
    {
        // pluralise part-name if exactly singular
        var pn = ElemText(block, "part-name");
        if (pn != null)
        {
            var pl = PluralForm(pn);
            if (pl != null)
            {
                block = SetElemText(block, "part-name", pl, out _);
                res.Changes.Add($"{p.Id} part-name: \"{pn}\" \u2192 \"{pl}\" (section)");
            }
        }
        // per score-instrument
        block = ScoreInstrRx.Replace(block, sm =>
        {
            var full = sm.Value;
            if (!sm.Groups[2].Success) return full; // self-closing
            var body = sm.Groups[2].Value;
            var name = ElemText(body, "instrument-name") ?? "";
            var sound = ElemText(body, "instrument-sound");
            if (!IsStringInstrument(name, sound, p.PartName)) return full;
            if (Regex.IsMatch(body, @"<ensemble\b") || Regex.IsMatch(body, @"<solo\b")) return full;

            // pluralise instrument-name
            var pl = PluralForm(name);
            if (pl == null && Regex.IsMatch(name.Trim(), @"^Violin (I|II|1|2)$")) pl = "Violins";
            if (pl != null)
            {
                full = SetElemText(full, "instrument-name", pl, out _);
                res.Changes.Add($"{p.Id} instrument-name: \"{name}\" \u2192 \"{pl}\" (section)");
            }
            full = InsertEnsemble(full);
            res.EnsembleAdded++;
            res.Changes.Add($"{p.Id} \"{OneLine(p.PartName)}\": added <ensemble/> (section strings)");
            return full;
        });
        return block;
    }

    private static string InsertEnsemble(string full)
    {
        int anchor = -1;
        foreach (var tag in new[] { "ensemble", "solo", "virtual-instrument" })
        {
            var m = Regex.Match(full, @"<" + tag + @"\b");
            if (m.Success) { anchor = m.Index; break; }
        }
        bool before = anchor >= 0;
        if (!before)
        {
            foreach (var tag in new[] { "instrument-sound", "instrument-abbreviation", "instrument-name" })
            {
                var m = Regex.Match(full, @"</" + tag + @"\s*>");
                if (m.Success) { anchor = m.Index + m.Length; break; }
            }
        }
        if (anchor < 0)
        {
            var m = Regex.Match(full, @"</score-instrument\s*>");
            anchor = m.Success ? m.Index : full.Length;
        }
        // indentation
        var close = Regex.Match(full, @"\n([ \t]*)</score-instrument\s*>");
        if (close.Success)
        {
            var childIndent = close.Groups[1].Value + "  ";
            var mi = Regex.Match(full, @"\n([ \t]*)<instrument-name");
            if (mi.Success) childIndent = mi.Groups[1].Value;
            if (before)
            {
                // anchor at start of the element; include its leading whitespace handling
                int lineStart = full.LastIndexOf('\n', Math.Max(0, anchor - 1)) + 1;
                if (full[lineStart..anchor].Trim().Length == 0)
                    return full[..lineStart] + childIndent + "<ensemble/>\n" + full[lineStart..];
                return full[..anchor] + "<ensemble/>" + full[anchor..];
            }
            return full[..anchor] + "\n" + childIndent + "<ensemble/>" + full[anchor..];
        }
        return full[..anchor] + "<ensemble/>" + full[anchor..];
    }
}
