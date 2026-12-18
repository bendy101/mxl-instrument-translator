
import zipfile, glob, os, sys, hashlib
from lxml import etree
OUT = sys.argv[1]
dtd_cache = {}
def dtd_for(doc):
    dt = doc.docinfo.doctype
    url = doc.docinfo.system_url or ''
    if 'timewise' in dt: return None
    ver = '3.1'
    for v in ('1.0','1.1','2.0','3.0','3.1','4.0'):
        if v in dt: ver = v
    if ver not in dtd_cache:
        base = '/workspace/mxl_translate/dtd/'
        path = base + ('v' + ver if ver in ('3.0','3.1') else '')
        cand = os.path.join(path, 'partwise.dtd') if os.path.isdir(path) else None
        if cand and os.path.exists(cand):
            dtd_cache[ver] = etree.DTD(cand)
        else:
            dtd_cache[ver] = None
    return dtd_cache[ver]

files = sorted(glob.glob(OUT + '/*'))
ok = 0; problems = []
for f in files:
    try:
        if f.lower().endswith('.mxl'):
            z = zipfile.ZipFile(f)
            bad = z.testzip()
            if bad: problems.append((f, 'crc ' + bad)); continue
            infos = z.infolist()
            names = [i.filename for i in infos]
            if 'mimetype' in names and (names[0] != 'mimetype' or infos[0].compress_type != zipfile.ZIP_STORED):
                problems.append((f, 'mimetype not first/stored'))
            root = None
            if 'META-INF/container.xml' in names:
                c = etree.fromstring(z.read('META-INF/container.xml'))
                rf = c.findall('.//rootfile')
                root = rf[0].get('full-path') if rf else None
            if root is None:
                root = [n for n in names if not n.startswith('META-INF') and n.endswith(('.xml', '.musicxml'))][0]
            data = z.read(root)
        else:
            data = open(f, 'rb').read()
        doc = etree.fromstring(data).getroottree()
        dtd = dtd_for(doc)
        if dtd is not None and not dtd.validate(doc):
            problems.append((f, 'DTD: ' + '; '.join(str(e) for e in dtd.error_log.filter_from_errors()[:3])))
            continue
        ok += 1
    except Exception as ex:
        problems.append((f, 'exception ' + str(ex)))
print(f'{ok}/{len(files)} valid')
for p in problems: print('PROBLEM', os.path.basename(p[0]), p[1][:300])
