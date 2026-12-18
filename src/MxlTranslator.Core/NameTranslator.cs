using System.Text;
using System.Text.RegularExpressions;

namespace MxlTranslator.Core;

/// <summary>Information about the part a label belongs to, used for ambiguous names.</summary>
public sealed class PartContext
{
    public string? PartName { get; set; }
    public string? PartAbbr { get; set; }
    /// <summary>True if the part is a voice/choir part.</summary>
    public bool Vocal { get; set; }
    /// <summary>True if the part is a string part.</summary>
    public bool Strings { get; set; }
    /// <summary>instrument-sound ids of the part.</summary>
    public List<string> Sounds { get; set; } = new();
}

public sealed class LabelResult
{
    public string Original { get; set; } = "";
    public string Text { get; set; } = "";
    public bool Changed => Text != Original;
    public HashSet<string> Instruments { get; } = new();
    public bool Recognised { get; set; }
    /// <summary>True if any recognised instrument token was written in a foreign language.</summary>
    public bool Foreign { get; set; }
}

/// <summary>
/// Translates instrument labels into English. Works by replacing recognised tokens in place, so the
/// original spacing, line breaks and punctuation are preserved.
/// </summary>
public sealed partial class NameTranslator
{
    private readonly TranslationTable _t;
    // normalised key -> candidates (in table order)
    private readonly Dictionary<string, List<(InstrumentDef Def, bool IsAbbr, string Name)>> _lookup = new();
    private readonly List<string> _keys = new();
    private readonly Dictionary<string, string> _phrases = new();

    private static readonly Dictionary<string, string> GermanFlat = new()
    { ["es"] = "E", ["as"] = "A", ["des"] = "D", ["ges"] = "G", ["ces"] = "C", ["fes"] = "F" };
    private static readonly Dictionary<string, string> GermanSharp = new()
    { ["fis"] = "F", ["cis"] = "C", ["gis"] = "G", ["dis"] = "D", ["ais"] = "A", ["eis"] = "E", ["his"] = "B" };
    private static readonly HashSet<string> InWords = new() { "in", "en", "em" };
    private static readonly Dictionary<string, string> AndWords = new()
    { ["e"] = "&", ["ed"] = "&", ["und"] = "&", ["et"] = "&", ["y"] = "&", ["og"] = "&", ["och"] = "&" };

    private static readonly HashSet<string> BMeansBFlat = new()
    { "clarinet", "bass-clarinet", "trumpet", "cornet", "soprano-sax", "tenor-sax", "bass-trumpet", "flugelhorn", "bass-sax" };
    private static readonly HashSet<string> PrefixBMeansBFlat = new()
    { "clarinet", "bass-clarinet", "trumpet", "cornet", "tuba", "soprano-sax", "tenor-sax", "bass-trumpet", "wagner-tuba", "flugelhorn" };

    private static readonly HashSet<string> PluralForms = new()
    {
        "flauti","floten","grosse floten","kleine floten","oboi","clarinetti","fagotti","corni","trombe","tromboni","viole","violini","violoncelli",
        "contrabbassi","bassi","celli","arpe","piatti","trompeten","horner","klarinetten","geigen","violinen","bratschen","posaunen","pauken",
        "violons","altos","cors","trompettes","contrebasses","violoncelles","trompas","flautas","violines","contrabajos",
        "violen","altviolen","contrabassen","fioliner","bratsjer","celloer","kontrabasser","floyter","violinos","violoncelos","contrabaixos","oboen",
        "fagotte","klarinetter","pauker","becken","harfen","campane","triangoli","oboer","trompetas","trompeten","klarinette"
    };

    public NameTranslator(TranslationTable t)
    {
        _t = t;
        foreach (var def in t.Instruments)
        {
            foreach (var n in def.Names) Add(n, def, false);
            foreach (var n in def.Abbrs) Add(n, def, true);
        }
        _keys.AddRange(_lookup.Keys.OrderByDescending(k => k.Length).ThenBy(k => k, StringComparer.Ordinal));
        foreach (var kv in t.Phrases) _phrases[TextNorm.N(kv.Key)] = kv.Value;
        foreach (var kv in t.TranslationOverridesForSolo) _phrases[TextNorm.N(kv.Key)] = kv.Value;
    }

    public TranslationTable Table => _t;

    private void Add(string key, InstrumentDef def, bool abbr)
    {
        var k = TextNorm.N(key).Trim();
        if (k.Length == 0) return;
        foreach (var kk in new[] { k, k.TrimEnd('.') }.Distinct())
        {
            if (kk.Length == 0) continue;
            if (!_lookup.TryGetValue(kk, out var list)) _lookup[kk] = list = new();
            if (!list.Any(x => x.Def == def)) list.Add((def, abbr, key));
        }
    }

    private sealed class Tok
    {
        public string Kind = "";       // instr, key, in, and, word, sep, open, close
        public int S, E;               // span in normalised string
        public int OS, OE;             // span in working (original) string
        public string Norm = "";
        public InstrumentDef? Def;
        public bool IsAbbr;
        public bool Foreign;
        public bool Plural;
        public string? NewText;        // replacement, null = keep original
        public bool Delete;
        public KeyInfo? Key;
    }

    public sealed class KeyInfo
    {
        public string Letter = "";
        public string Acc = "";
        public bool Explicit;
        public bool German;
    }

    /// <summary>Translate a label. <paramref name="isAbbr"/> selects abbreviation output.</summary>
    public LabelResult Translate(string original, bool isAbbr, PartContext? ctx = null)
    {
        var res = new LabelResult { Original = original, Text = original };
        if (string.IsNullOrWhiteSpace(original)) return res;

        string work = original.Replace("BaccidentalFlat", "B\u266D").Replace("baccidentalFlat", "B\u266D");
        work = Regex.Replace(work, @"B\s*\^\s*b", "B\u266D");

        var (norm, map) = TextNorm.Normalize(work);
        if (norm.Length == 0) return res;

        if (_phrases.TryGetValue(norm.TrimEnd('.'), out var ph) || _phrases.TryGetValue(norm, out ph))
        {
            res.Text = WithEdges(original, ph);
            res.Recognised = true;
            return res;
        }

        if (isAbbr && ctx != null)
        {
            foreach (var ca in _t.ContextAbbrs)
            {
                var ck = TextNorm.N(ca.Abbr);
                bool exact = ck == norm || ck.TrimEnd('.') == norm.TrimEnd('.');
                bool prefix = !exact && ck.EndsWith('.') && norm.StartsWith(ck) && norm.Length > ck.Length && !char.IsLetter(norm[ck.Length])
                              && !norm[ck.Length..].Any(char.IsLetter);
                if (!exact && !prefix) continue;
                var pn = TextNorm.N(ctx.PartName ?? "");
                if (ca.WhenPartNameContains.Any(w => pn.Contains(TextNorm.N(w))))
                {
                    if (prefix)
                    {
                        // replace only the abbreviation part, keep numbering etc.
                        var (_, map0) = TextNorm.Normalize(work);
                        int cut = norm.Length - ck.Length; // unused
                        // find original index of the end of the abbreviation
                        int endNorm = ck.Length;
                        int origEnd = map0[endNorm - 1] + 1;
                        var lead = work[..(work.Length - work.TrimStart().Length)];
                        int leadLen = lead.Length;
                        var rest = work[(leadLen + (origEnd - map0[0]))..];
                        var restRes = Translate(rest, true, null);
                        res.Text = lead + ca.To + restRes.Text;
                        res.Recognised = true;
                        return res;
                    }
                    res.Text = WithEdges(original, ca.To);
                    res.Recognised = true;
                    return res;
                }
            }
        }

        var toks = Scan(norm, work, map, isAbbr);
        if (!toks.Any(t => t.Kind == "instr"))
        {
            // no instrument recognised: still apply accidental spelling fixes
            res.Text = work;
            return res;
        }

        // classify the other tokens; if any unknown word remains, leave the label alone (except spelling fixes)
        bool unknown = false;
        foreach (var t in toks)
        {
            if (t.Kind != "word") continue;
            Classify(t, ref unknown, toks);
        }
        // allow unknown words only if... no: leave unchanged to be safe
        if (unknown)
        {
            res.Text = work;
            return res;
        }

        ResolveAlto(toks, ctx);
        foreach (var t in toks.Where(t => t.Kind == "instr"))
        {
            res.Instruments.Add(t.Def!.Id);
            if (t.Foreign) res.Foreign = true;
        }
        res.Recognised = true;

        DropDuplicateParens(toks);
        ResolveKeys(toks);

        // instrument replacements
        foreach (var t in toks.Where(t => t.Kind == "instr"))
        {
            var d = t.Def!;
            if (isAbbr)
            {
                if (!t.Foreign) continue; // keep English abbreviations as written
                var a = t.Plural && d.PluralAbbr != "" ? d.PluralAbbr : d.Abbr;
                if (a == "") a = d.En;
                t.NewText = a;
            }
            else
            {
                if (t.IsAbbr)
                {
                    if (!t.Foreign) continue;
                    t.NewText = t.Plural && d.PluralAbbr != "" ? d.PluralAbbr : (d.Abbr == "" ? d.En : d.Abbr);
                }
                else
                {
                    var target = t.Plural && d.Plural != "" ? d.Plural : d.En;
                    // keep English spelling/case as written if it already is the English word
                    var rawN = t.Norm.TrimEnd('.');
                    if (!t.Foreign && rawN == TextNorm.N(target))
                    {
                        var origTok = t.Norm; // normalised keeps accents? no - compare original characters
                        var src = work[t.OS..t.OE];
                        if (src.Any(ch => ch > 127 && char.IsLetter(ch)) && !src.Contains('\u266D') && !src.Contains('\u266F'))
                            t.NewText = target;
                        continue;
                    }
                    t.NewText = target;
                }
            }
        }

        // English standardisation: "Violins I" -> "Violin I", "Violins II" -> "Violin II"
        var instrs = toks.Where(t => t.Kind == "instr").ToList();
        if (instrs.Count == 1 && instrs[0].Def!.Id == "violin" && !isAbbr)
        {
            var idx = toks.IndexOf(instrs[0]);
            var next = toks.Skip(idx + 1).FirstOrDefault(t => t.Kind != "sep");
            var prevTok = toks.Take(idx).LastOrDefault(t => t.Kind != "sep");
            bool prevIsNum = prevTok != null && (prevTok.Kind is "num" or "num-or-in");
            if (!prevIsNum && next != null && (next.Kind is "num" or "num-or-in") && (next.Norm.TrimEnd('.') is "i" or "ii"))
            {
                instrs[0].NewText = "Violin";
            }
        }
        // "C-Clarinet" / "C-horn" -> "Clarinet in C" / "Horn in C"
        for (int i = 0; i + 2 < toks.Count; i++)
        {
            if (toks[i].Kind == "key" && toks[i + 1].Norm == "-" && toks[i + 2].Kind == "instr" && (i == 0 || toks[i - 1].Kind != "key"))
            {
                var kt = toks[i]; var it = toks[i + 2];
                var keyText = kt.NewText ?? work[kt.OS..kt.OE];
                var d = it.Def!;
                string instrText;
                if (it.NewText != null) instrText = it.NewText;
                else if (isAbbr || it.IsAbbr) instrText = d.Abbr != "" ? d.Abbr : d.En;
                else instrText = it.Plural && d.Plural != "" ? d.Plural : d.En;
                it.NewText = instrText + " in " + keyText;
                kt.NewText = "";
                toks[i + 1].NewText = "";
            }
        }

        res.Text = Apply(work, toks);
        return res;
    }

    private static string WithEdges(string original, string translated)
    {
        var lead = original[..(original.Length - original.TrimStart().Length)];
        var trail = original[original.TrimEnd().Length..];
        return lead + translated.Trim() + trail;
    }

    private static bool IsLetter(char c) => char.IsLetter(c);

    private List<Tok> Scan(string norm, string work, int[] map, bool isAbbr)
    {
        var toks = new List<Tok>();
        int i = 0;
        int n = norm.Length;
        Tok Make(string kind, int s, int e)
        {
            var t = new Tok { Kind = kind, S = s, E = e, Norm = norm[s..e] };
            t.OS = map[s];
            t.OE = map[e - 1] + 1;
            // extend OE over combining marks / removed chars that belong to the token
            while (t.OE < work.Length && System.Globalization.CharUnicodeInfo.GetUnicodeCategory(work[t.OE]) == System.Globalization.UnicodeCategory.NonSpacingMark) t.OE++;
            return t;
        }
        while (i < n)
        {
            char c = norm[i];
            if (c == ' ') { i++; continue; }
            if (c == '(' || c == '[') { toks.Add(Make("open", i, i + 1)); i++; continue; }
            if (c == ')' || c == ']') { toks.Add(Make("close", i, i + 1)); i++; continue; }

            // "C-klarinett" / "B-Trompete" : key prefix + hyphen + instrument
            var pm = Regex.Match(norm[i..], @"^([a-h]|es|as|des|b)(?:b|#)?-");
            if (pm.Success && (i == 0 || !char.IsLetterOrDigit(norm[i - 1])))
            {
                int after = i + pm.Length;
                var m2 = MatchInstrument(norm, after, isAbbr);
                if (m2 != null)
                {
                    int keyLen = pm.Length - 1;
                    var kt = Make("key", i, i + keyLen);
                    kt.Key = ParseKey(norm.Substring(i, keyLen));
                    kt.Kind = kt.Key == null ? "word" : "key";
                    toks.Add(kt);
                    toks.Add(Make("sep", i + keyLen, after));
                    var it = Make("instr", after, after + m2.Value.Len);
                    SetInstr(it, m2.Value);
                    toks.Add(it);
                    i = after + m2.Value.Len;
                    continue;
                }
            }

            var m = MatchInstrument(norm, i, isAbbr);
            if (m != null)
            {
                var it = Make("instr", i, i + m.Value.Len);
                SetInstr(it, m.Value);
                toks.Add(it);
                i += m.Value.Len;
                continue;
            }
            // separators
            if ("&,+/:;-".Contains(c))
            {
                toks.Add(Make("sep", i, i + 1)); i++; continue;
            }
            // chunk until space or bracket
            int j = i;
            while (j < n && norm[j] != ' ' && norm[j] != '(' && norm[j] != ')' && norm[j] != '[' && norm[j] != ']' && !"&,+/:;-".Contains(norm[j]))
            {
                // stop if an instrument starts here (e.g. "1.violini")
                if (j > i && MatchInstrument(norm, j, isAbbr) != null && !char.IsLetter(norm[j - 1])) break;
                j++;
            }
            if (j == i) j++;
            // split chunk into sub-parts? handle things like "i." "1." "b." 
            var chunk = Make("word", i, j);
            toks.Add(chunk);
            i = j;
        }
        // merge glue: abbreviation dots were consumed by MatchInstrument
        return toks;
    }

    private void SetInstr(Tok it, (int Len, InstrumentDef Def, bool Abbr, bool Foreign) m)
    {
        it.Def = m.Def;
        it.IsAbbr = m.Abbr;
        it.Foreign = m.Foreign;
        var r = it.Norm.TrimEnd('.');
        it.Plural = PluralForms.Contains(r) || (r == TextNorm.N(m.Def.Plural) && TextNorm.N(m.Def.Plural) != TextNorm.N(m.Def.En));
    }

    private (int Len, InstrumentDef Def, bool Abbr, bool Foreign)? MatchInstrument(string s, int i, bool isAbbr)
    {
        if (i > 0 && (char.IsLetter(s[i - 1]) || char.IsDigit(s[i - 1]))) return null;
        foreach (var k in _keys)
        {
            if (i + k.Length > s.Length) continue;
            if (string.CompareOrdinal(s, i, k, 0, k.Length) != 0) continue;
            int end = i + k.Length;
            bool trailingDot = false;
            if (end < s.Length)
            {
                char nx = s[end];
                if (char.IsLetter(nx) || char.IsDigit(nx)) continue;
                if (nx == '.') { trailingDot = true; }
            }
            var cands = _lookup[k];
            // choose candidate
            var pick = cands[0];
            if (cands.Count > 1)
            {
                // prefer abbreviation candidate when in abbreviation field, else name candidate
                var pref = cands.FirstOrDefault(c => c.IsAbbr == isAbbr);
                if (pref.Def != null) pick = pref;
            }
            bool hasDotInSource = trailingDot || k.EndsWith('.');
            if (pick.IsAbbr && k.TrimEnd('.').Replace(".", "").Length <= 2 && !hasDotInSource)
            {
                // short abbreviations need their dot unless the whole label is just this token
                bool whole = i == 0 && end == s.Length;
                if (!whole) continue;
                if (!isAbbr) continue;
            }
            int len = end - i + (trailingDot ? 1 : 0);
            // foreign? compare the matched source text (normalised) with English name/abbr
            var matched = s.Substring(i, end - i).TrimEnd('.');
            bool foreign = IsForeign(matched, pick.Def, pick.IsAbbr);
            return (len, pick.Def, pick.IsAbbr, foreign);
        }
        return null;
    }

    private static bool IsForeign(string matched, InstrumentDef d, bool abbr)
    {
        if (abbr)
        {
            var en = TextNorm.N(d.Abbr).TrimEnd('.');
            var enp = TextNorm.N(d.PluralAbbr).TrimEnd('.');
            if (matched == en || matched == enp) return false;
            // English abbreviations of the English name
            var enName = TextNorm.N(d.En).TrimEnd('.');
            if (matched == enName) return false;
            return true;
        }
        var e = TextNorm.N(d.En);
        var p = TextNorm.N(d.Plural);
        return matched != e && matched != p;
    }

    private static readonly Regex NumRx = new(@"^(?:[0-9]{1,2}|[ivx]{1,4})\.?$", RegexOptions.Compiled);

    private void Classify(Tok t, ref bool unknown, List<Tok> toks)
    {
        var c = t.Norm;
        if (c.Trim().Length == 0) { t.Kind = "sep"; return; }
        // strip trailing punctuation , ; :
        string core = c.TrimEnd(',', ';', ':');
        if (core.Length == 0) { t.Kind = "sep"; return; }

        // "ab lib." = ad libitum, not A-flat
        if (core.TrimEnd('.') == "ab") { t.Kind = "word-ok"; return; }

        // dotted "a." after "in" is the key A ("Clarinetti in A.")
        if (core == "a.")
        {
            int idx = toks.IndexOf(t);
            Tok? pv = null;
            for (int p = idx - 1; p >= 0; p--) { if (toks[p].Kind == "sep") continue; pv = toks[p]; break; }
            if (pv != null && pv.Kind == "in") { t.Kind = "key"; t.Key = new KeyInfo { Letter = "A" }; return; }
        }

        // key?
        var k = ParseKey(core);
        if (k != null && core.EndsWith('.') && !k.Explicit && !k.German && k.Letter is "A" or "B" or "C")
            k = null; // "B. Cl." = Bass Clarinet, "A. Fl." = Alto Flute, "C. Bassi" = Contrabassi: dotted letter abbreviation
        if (k != null && core == "e") { t.Kind = "key-or-and"; t.Key = k; return; }
        if (k != null) { t.Kind = "key"; t.Key = k; return; }

        if (InWords.Contains(core) || core == "em") { t.Kind = "in"; if (core != "in") t.NewText = "in"; return; }
        if (core == "i") { t.Kind = "num-or-in"; return; }
        if (AndWords.ContainsKey(core))
        {
            t.Kind = "and";
            if (core != "and") t.NewText = "&";
            return;
        }
        if (core is "solo" or "principale" or "solista")
        {
            t.Kind = "solo";
            if (core != "solo") t.NewText = "Solo";
            return;
        }
        if (core is "div" or "div." or "divisi" or "divise" or "divises" or "geteilt" or "unis" or "unis." or "unisono")
        { t.Kind = "word-ok"; return; }
        if (core is "ad" or "lib" or "lib." or "libitum" or "ossia" or "muta" )
        { t.Kind = "word-ok"; return; }

        // numbers and number lists: 1, 2., I, II., 1.2, 1,2, 1-3, I-II, I., (I.)
        var parts = Regex.Split(core, @"(?<=[.,\-])|(?=[.,\-])").Where(p => p.Length > 0).ToArray();
        if (parts.Length > 0 && parts.All(p => p is "." or "," or "-" || NumRx.IsMatch(p)) && Regex.IsMatch(core, "[0-9ivx]"))
        {
            // reject things like "x" alone? x is not roman here unless i/v
            if (Regex.IsMatch(core, "^[x.,-]+$")) { unknown = true; return; }
            t.Kind = "num";
            return;
        }
        if (core is "a" or "b" ) { unknown = true; return; }
        unknown = true;
    }

    private static KeyInfo? ParseKey(string core)
    {
        var c = core.TrimEnd('.');
        if (c.Length == 0) return null;
        if (GermanFlat.TryGetValue(c, out var gf)) return new KeyInfo { Letter = gf, Acc = "b", Explicit = true, German = true };
        if (GermanSharp.TryGetValue(c, out var gs)) return new KeyInfo { Letter = gs, Acc = "#", Explicit = true, German = true };
        if (c == "h") return new KeyInfo { Letter = "B", Explicit = true, German = true };
        // Italian/Spanish solfège with accidental: sib, mib, lab, sol#, do diesis handled separately
        var lm = Regex.Match(c, @"^(do|ut|re|mi|fa|sol|la|si)(b|#)$");
        if (lm.Success)
        {
            var lat = new Dictionary<string, string> { ["do"] = "C", ["ut"] = "C", ["re"] = "D", ["mi"] = "E", ["fa"] = "F", ["sol"] = "G", ["la"] = "A", ["si"] = "B" };
            return new KeyInfo { Letter = lat[lm.Groups[1].Value], Acc = lm.Groups[2].Value, Explicit = true };
        }
        var m = Regex.Match(c, @"^([a-g])(b|#)?$");
        if (!m.Success) return null;
        var letter = m.Groups[1].Value.ToUpperInvariant();
        var acc = m.Groups[2].Value;
        return new KeyInfo { Letter = letter, Acc = acc, Explicit = acc != "" };
    }

    private void ResolveAlto(List<Tok> toks, PartContext? ctx)
    {
        foreach (var t in toks.Where(t => t.Kind == "instr" && t.Def!.Id == "viola"))
        {
            var r = t.Norm.TrimEnd('.');
            if (r is "alto" or "alt." or "alti")
            {
                bool vocal = ctx?.Vocal ?? false;
                if (r == "alto" || r == "alt.")
                {
                    // singular "Alto" is a choir voice unless the part is clearly strings
                    if (ctx == null || vocal || !ctx.Strings) 
                    {
                        // treat as voice: leave unchanged
                        t.Def = _t.Instruments.FirstOrDefault(d => d.Id == "alto-voice") ?? t.Def;
                        t.Foreign = false;
                    }
                }
            }
        }
    }

    private void DropDuplicateParens(List<Tok> toks)
    {
        for (int i = 0; i + 2 < toks.Count; i++)
        {
            if (toks[i].Kind == "open" && toks[i + 2].Kind == "close" && toks[i + 1].Kind == "instr")
            {
                var inner = toks[i + 1];
                var outer = toks.Where((t, idx) => t.Kind == "instr" && idx != i + 1).ToList();
                if (outer.Count == 0) continue;
                bool dup = outer.Any(o => o.Def!.Family == inner.Def!.Family);
                if (dup && inner.Foreign == false)
                {
                    toks[i].Delete = true; inner.Delete = true; toks[i + 2].Delete = true;
                }
            }
        }
    }

    private void ResolveKeys(List<Tok> toks)
    {
        // "e" can be the key E or Italian/French "and": it is "and" when it stands between two items
        for (int i = 0; i < toks.Count; i++)
        {
            if (toks[i].Kind != "key-or-and") continue;
            var nx = toks.Skip(i + 1).FirstOrDefault(x => x.Kind != "sep" || x.Norm == "-");
            var pv = toks.Take(i).LastOrDefault(x => x.Kind != "sep" || x.Norm == "-");
            bool prevIn = false;
            for (int p = i - 1; p >= 0; p--) { if (toks[p].Kind == "sep") continue; prevIn = toks[p].Kind == "in"; break; }
            bool hyphenNext = i + 1 < toks.Count && toks[i + 1].Norm == "-";
            bool hyphenPrev = i > 0 && toks[i - 1].Norm == "-";
            if (!prevIn && !hyphenNext && !hyphenPrev && nx != null && pv != null && nx.Kind != "in")
            { toks[i].Kind = "and"; toks[i].NewText = "&"; }
            else toks[i].Kind = "key";
        }

        // "i" can be roman numeral I or Norwegian "in": it's "in" only when directly followed by a key and preceded by an instrument
        for (int i = 0; i < toks.Count; i++)
        {
            if (toks[i].Kind != "num-or-in") continue;
            var next = toks.Skip(i + 1).FirstOrDefault(x => x.Kind != "sep");
            var prev = toks.Take(i).LastOrDefault(x => x.Kind != "sep");
            if (next?.Kind == "key" && prev?.Kind == "instr") { toks[i].Kind = "in"; toks[i].NewText = "in"; }
            else toks[i].Kind = "num";
        }

        for (int i = 0; i < toks.Count; i++)
        {
            var t = toks[i];
            if (t.Kind != "key" || t.Key == null) continue;
            var k = t.Key;
            InstrumentDef? def = null;
            for (int d = 1; d < toks.Count && def == null; d++)
            {
                if (i - d >= 0 && toks[i - d].Kind == "instr") def = toks[i - d].Def;
                else if (i + d < toks.Count && toks[i + d].Kind == "instr") def = toks[i + d].Def;
            }
            bool precededByIn = false;
            bool precededByInstr = false;
            for (int p = i - 1; p >= 0; p--)
            {
                if (toks[p].Kind == "sep") continue;
                if (toks[p].Kind == "in") precededByIn = true;
                if (toks[p].Kind == "instr") { precededByInstr = true; break; }
                break;
            }
            bool changed = false;
            string letter = k.Letter;
            string acc = k.Acc;
            if (k.German) changed = true;
            if (!k.Explicit && k.Letter == "B")
            {
                if (precededByIn && def != null && BMeansBFlat.Contains(def.Id)) { acc = "b"; changed = true; }
                else if (!precededByIn && !precededByInstr && def != null && PrefixBMeansBFlat.Contains(def.Id)) { acc = "b"; changed = true; }
            }
            // "Bb" written with ASCII b -> use flat sign
            if (k.Explicit && !k.German)
            {
                // check original characters
                // handled below
            }
            var orig = t.Norm;
            bool asciiAcc = k.Explicit && !k.German;
            if (asciiAcc) changed = true; // normalise "bb" -> B♭ (also keeps symbol)
            if (!changed) continue;
            var newText = letter + (acc == "b" ? "\u266D" : acc == "#" ? "\u266F" : "");
            // preserve original if it already uses the symbol and is uppercase? compare with original slice later
            t.NewText = newText;
        }

        // key ranges like "E-H" (timpani in E-H): handled since H is a key token
        // drop trailing '.' that belonged to a foreign instrument? not needed.
    }

    private string Apply(string work, List<Tok> toks)
    {
        var sb = new StringBuilder();
        int pos = 0;
        for (int i = 0; i < toks.Count; i++)
        {
            var t = toks[i];
            if (t.Delete)
            {
                // remove token and surrounding single spaces inside parentheses already covered; also remove one preceding space
                int s = t.OS;
                if (t.Kind == "open")
                {
                    while (s > pos && (work[s - 1] == ' ' || work[s - 1] == '\n')) s--;
                }
                sb.Append(work, pos, s - pos);
                pos = t.OE;
                continue;
            }
            if (t.NewText == null) continue;
            // skip replacement if identical
            var origText = work[t.OS..t.OE];
            if (origText == t.NewText) continue;
            sb.Append(work, pos, t.OS - pos);
            var repl = t.NewText;
            // preserve trailing dot of original token for numbers? keys: keep trailing dot
            if ((t.Kind == "key") && origText.EndsWith('.') && !repl.EndsWith('.')) repl += ".";
            // match case: if original token is ALL CAPS and longer than 1, uppercase replacement
            var letters = origText.Where(char.IsLetter).ToArray();
            if (letters.Length > 1 && letters.All(char.IsUpper) && t.Kind == "instr") repl = repl.ToUpperInvariant();
            sb.Append(repl);
            pos = t.OE;
        }
        sb.Append(work, pos, work.Length - pos);
        return sb.ToString();
    }
}
