
import zipfile, glob, os, re, json, html, sys, collections
OUT = sys.argv[1]
parts = json.load(open('/workspace/mxl_translator_proj/real/parts.json'))

def read_root(f):
    z = zipfile.ZipFile(f)
    names = z.namelist()
    root = None
    if 'META-INF/container.xml' in names:
        c = z.read('META-INF/container.xml').decode('utf-8')
        m = re.search(r'full-path="([^"]+)"', c)
        if m: root = m.group(1)
    if root is None:
        root = [n for n in names if not n.startswith('META-INF') and n.endswith(('.xml', '.musicxml'))][0]
    return z.read(root).decode('utf-8-sig'), names

def plist(xml):
    m = re.search(r'<part-list\b[^>]*>(.*?)</part-list>', xml, re.S)
    s = m.group(1)
    out = []
    for pm in re.finditer(r'<score-part\b[^>]*id="([^"]+)"[^>]*>(.*?)</score-part>', s, re.S):
        pid, blk = pm.group(1), pm.group(2)
        def g(tag):
            mm = re.search(r'<'+tag+r'(?:\s[^>]*)?>(.*?)</'+tag+'>', blk, re.S)
            return html.unescape(mm.group(1)) if mm else None
        instrs = []
        for sm in re.finditer(r'<score-instrument\b[^>]*>(.*?)</score-instrument>', blk, re.S):
            b = sm.group(1)
            nm = re.search(r'<instrument-name(?:\s[^>]*)?>(.*?)</instrument-name>', b, re.S)
            instrs.append([html.unescape(nm.group(1)) if nm else '', '<ensemble' in b])
        out.append([pid, g('part-name'), g('part-abbreviation'), instrs])
    return out

def words(xml):
    return [html.unescape(w) for w in re.findall(r'<words(?:\s[^>]*)?>(.*?)</words>', xml, re.S)]

tot_diff = 0; ens_mine = 0; ens_manual = 0
summary = {}
for f in sorted(glob.glob(OUT + '/*.mxl')):
    fn = os.path.basename(f)
    xml, names = read_root(f)
    mine = plist(xml)
    man = parts[fn]['manual'][0]
    diffs = []
    for a, b in zip(mine, man):
        b_instrs = [[i[0], i[2]] for i in b[3]]
        if a[1] != b[1]: diffs.append(f"  {a[0]} part-name: mine {a[1]!r} manual {b[1]!r}")
        if a[2] != b[2]: diffs.append(f"  {a[0]} part-abbr: mine {a[2]!r} manual {b[2]!r}")
        if a[3] != b_instrs: diffs.append(f"  {a[0]} instr: mine {a[3]} manual {b_instrs}")
        ens_mine += sum(i[1] for i in a[3]); ens_manual += sum(i[1] for i in b_instrs)
    # directions
    oxml, _ = read_root('/workspace/mxl_translator_proj/prior/in/' + fn)
    wo = words(oxml); wm = words(xml)
    wch = collections.Counter((x, y) for x, y in zip(wo, wm) if x != y) if len(wo) == len(wm) else {'len': (len(wo), len(wm))}
    tot_diff += len(diffs)
    print(f"## {fn}: {len(diffs)} diffs; ensemble mine {sum(i[1] for p in mine for i in p[3])}; words changed: {dict(wch) if wch else '{}'}")
    for d in diffs: print(d)
print("TOTAL diffs", tot_diff, "ensemble mine", ens_mine, "manual", ens_manual)
