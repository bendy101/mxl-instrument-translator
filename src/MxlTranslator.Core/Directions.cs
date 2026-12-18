
namespace MxlTranslator.Core;

public sealed partial class NameTranslator
{
    private static readonly HashSet<string> DirStop = new(StringComparer.OrdinalIgnoreCase)
    {
        "solo", "soli", "tutti", "div.", "div", "divisi", "a", "a2", "a 2", "i", "ii", "iii", "iv", "1", "2", "3", "4",
        "arco", "pizz.", "pizz", "mute", "muted", "open", "unis.", "c", "b", "d", "e", "f", "g", "bass", "alto", "altos",
        "tenor", "baritone", "soprano", "voice", "band", "strings", "a.", "b.", "c.", "s.", "t.", "o", "concertante"
    };

    /// <summary>
    /// Translate an in-score direction (&lt;words&gt;). Returns null if it should be left alone.
    /// Only translates directions that are clearly foreign instrument names/abbreviations or key-change text.
    /// </summary>
    public string? TranslateDirection(string raw)
    {
        var lead = raw[..(raw.Length - raw.TrimStart().Length)];
        var trail = raw[raw.TrimEnd().Length..];
        var core = raw.Trim();
        if (core.Length == 0) return null;
        var norm = TextNorm.N(core);

        // key-only text: "in B", "in Es", "in Sib", "in H", "muta in B"
        var km = System.Text.RegularExpressions.Regex.Match(norm,
            @"^(muta |change to |to )?(in|en|em) (es|as|des|ges|fis|cis|gis|dis|ais|h|b|bb|sib|si b|si bemolle|mi bemolle|mi b|reb|re b|lab|la b|solb|sol b|do b|dob)$");
        if (km.Success)
        {
            var key = km.Groups[3].Value;
            string? eng = key switch
            {
                "es" => "E\u266D", "as" => "A\u266D", "des" => "D\u266D", "ges" => "G\u266D",
                "fis" => "F\u266F", "cis" => "C\u266F", "gis" => "G\u266F", "dis" => "D\u266F", "ais" => "A\u266F",
                "h" => "B",
                "b" or "bb" or "sib" or "si b" or "si bemolle" => "B\u266D",
                "mi bemolle" or "mi b" => "E\u266D",
                "reb" or "re b" => "D\u266D",
                "lab" or "la b" => "A\u266D",
                "solb" or "sol b" => "G\u266D",
                "dob" or "do b" => "C\u266D",
                _ => null
            };
            if (eng == null) return null;
            var pre = km.Groups[1].Value;
            return lead + pre + "in " + eng + trail;
        }

        if (DirStop.Contains(norm.TrimEnd('.'))) return null;
        // abbreviations are too ambiguous inside directions (e.g. "ten." = tenuto, "G.C."): only full instrument names
        if (!norm.Any(char.IsWhiteSpace) && norm.Contains('.') ) return null;
        if (norm.Replace(".", "").Length <= 4 && !norm.Any(char.IsWhiteSpace)) return null;
        if (_t.DirectionPhrases.TryGetValue(core, out var dp)) return lead + dp + trail;
        foreach (var kv in _t.DirectionPhrases)
            if (TextNorm.N(kv.Key) == norm) return lead + kv.Value + trail;

        // must contain at least one foreign instrument word: translate as a label, and accept only if
        // the result differs and every token was understood.
        var res = Translate(core, isAbbr: false, ctx: null);
        if (res.Instruments.Count == 0) return null;
        // only translate directions that are written in a foreign language (or use a foreign key spelling)
        var nForeignKey = System.Text.RegularExpressions.Regex.IsMatch(TextNorm.N(core), @"(^|[^a-z])(es|as|des|ges|fis|cis|gis|h)([^a-z]|$)");
        if (!res.Foreign && !nForeignKey && !core.Contains("BaccidentalFlat") && !core.Contains("^b")) return null;
        if (res.Text.Trim() == core) return null;
        // avoid translating if the label is already English (result equal ignoring case)
        if (TextNorm.N(res.Text) == norm) return lead + res.Text.Trim() + trail == raw ? null : lead + res.Text.Trim() + trail;
        return lead + res.Text.Trim() + trail;
    }

    private static bool LooksLikeAbbr(string core)
    {
        var words = core.Split(new[] { ' ', '\n', '\t' }, StringSplitOptions.RemoveEmptyEntries);
        return words.Length > 0 && words.All(w => w.Length <= 6) && core.Contains('.');
    }
}
