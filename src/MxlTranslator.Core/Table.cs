using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MxlTranslator.Core;

public sealed class InstrumentDef
{
    public string Id { get; set; } = "";
    public string En { get; set; } = "";
    public string Plural { get; set; } = "";
    public string Abbr { get; set; } = "";
    public string PluralAbbr { get; set; } = "";
    public string Family { get; set; } = "";
    public List<string> Names { get; set; } = new();
    public List<string> Abbrs { get; set; } = new();
}

public sealed class ContextAbbr
{
    public string Abbr { get; set; } = "";
    public string Instrument { get; set; } = "";
    public string To { get; set; } = "";
    public List<string> WhenPartNameContains { get; set; } = new();
}

public sealed class TranslationTable
{
    public List<InstrumentDef> Instruments { get; set; } = new();
    public Dictionary<string, string> Phrases { get; set; } = new();
    public Dictionary<string, string> DirectionPhrases { get; set; } = new();
    public List<ContextAbbr> ContextAbbrs { get; set; } = new();
    public List<string> SoloTitlePatterns { get; set; } = new();
    public List<string> SoloPartWords { get; set; } = new();
    public Dictionary<string, string> TranslationOverridesForSolo { get; set; } = new();

    [JsonIgnore] public string Source { get; set; } = "embedded";

    public static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static TranslationTable Parse(string json, string source)
    {
        var t = JsonSerializer.Deserialize<TranslationTable>(json, JsonOpts) ?? new TranslationTable();
        t.Source = source;
        return t;
    }
}

/// <summary>Text helpers: normalisation that keeps an index map back to the original string.</summary>
public static class TextNorm
{
    /// <summary>Returns normalised text and, for each normalised char, the index in the original string it came from.</summary>
    public static (string Norm, int[] Map) Normalize(string s)
    {
        var sb = new StringBuilder(s.Length);
        var map = new List<int>(s.Length);
        for (int i = 0; i < s.Length; i++)
        {
            char c = s[i];
            var cat = System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c);
            if (cat == System.Globalization.UnicodeCategory.NonSpacingMark) continue;
            string rep;
            switch (c)
            {
                case '\u266D': rep = "b"; break;
                case '\u266F': rep = "#"; break;
                case '\u2019': case '\u2018': case '\u02BC': case '\u00B4': case '\u0060': rep = "'"; break;
                case '\u2013': case '\u2014': case '\u2212': rep = "-"; break;
                case '\u00A0': case '\t': case '\r': case '\n': case '\u2009': case '\u202F': rep = " "; break;
                case '\u00DF': rep = "ss"; break;
                case '\u00E6': case '\u00C6': rep = "ae"; break;
                case '\u00F8': case '\u00D8': rep = "o"; break;
                case '\u0153': case '\u0152': rep = "oe"; break;
                case '\u0142': case '\u0141': rep = "l"; break;
                case '^': rep = ""; break; // "B^b"
                default:
                    var d = c.ToString().Normalize(NormalizationForm.FormD);
                    var sb2 = new StringBuilder();
                    foreach (var dc in d)
                        if (System.Globalization.CharUnicodeInfo.GetUnicodeCategory(dc) != System.Globalization.UnicodeCategory.NonSpacingMark)
                            sb2.Append(dc);
                    rep = sb2.ToString().ToLowerInvariant();
                    break;
            }
            foreach (var rc in rep)
            {
                if (rc == ' ' && sb.Length > 0 && sb[^1] == ' ') continue;
                sb.Append(rc);
                map.Add(i);
            }
        }
        int start = 0, end = sb.Length;
        while (start < end && sb[start] == ' ') start++;
        while (end > start && sb[end - 1] == ' ') end--;
        var norm = sb.ToString(start, end - start);
        var m = map.GetRange(start, end - start).ToArray();
        return (norm, m);
    }

    public static string N(string s) => Normalize(s).Norm;
}
