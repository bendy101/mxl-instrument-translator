
import json, unicodedata, re

def norm(s):
    s = s.replace('\u266d', 'b').replace('b\u0337', 'b')
    s = s.replace('\u266f', '#')
    s = unicodedata.normalize('NFKD', s)
    s = ''.join(c for c in s if not unicodedata.combining(c))
    return s.lower()

# id, en, plural, abbr, pluralAbbr, family, names, abbrs
I = []
def ins(id, en, plural, abbr, pabbr, fam, names, abbrs=()):
    I.append(dict(id=id, en=en, plural=plural, abbr=abbr, pluralAbbr=pabbr, family=fam,
                  names=sorted(set(names)), abbrs=sorted(set(abbrs))))

# ---------- Woodwind ----------
ins("piccolo", "Piccolo", "Piccolos", "Picc.", "Piccs.", "woodwind",
    ["piccolo", "piccolo flute", "flauto piccolo", "ottavino", "kleine flote", "kleine floten", "pikkoloflote", "piccoloflote",
     "petite flute", "flautin", "flautim", "piccolofluit", "pikkoloflojte", "pikolo", "pikola", "pikkolo", "pikkoloflejt"])
ins("flute", "Flute", "Flutes", "Fl.", "Fls.", "woodwind",
    ["flute", "flutes", "flauto", "flauti", "flote", "floten", "grosse flote", "grosse floten", "querflote", "querfloten",
     "flute traversiere", "flutes traversieres", "grande flute", "flauta", "flautas", "dwarsfluit", "dwarsfluiten",
     "floyte", "floyter", "tverrflote", "flojt", "tvaerfloejte", "tvaerfloejter", "flet", "flety", "flejt", "flet poprzeczny"],
    ["fl.", "fl"])
ins("alto-flute", "Alto Flute", "Alto Flutes", "A. Fl.", "A. Fls.", "woodwind",
    ["alto flute", "alto flutes", "flauto contralto", "flauto alto", "altflote", "altfloten", "flute alto", "flute en sol",
     "flauta alto", "flauta contralto", "altfluit", "altfloyte", "altflojt"])
ins("bass-flute", "Bass Flute", "Bass Flutes", "B. Fl.", "B. Fls.", "woodwind",
    ["bass flute", "flauto basso", "bassflote", "flute basse", "flauta baja", "flauta baixo", "basfluit"])
ins("oboe", "Oboe", "Oboes", "Ob.", "Obs.", "woodwind",
    ["oboe", "oboes", "oboi", "oboen", "hautbois", "oboe ", "obo", "oboer", "hobo", "hobos", "oboje"], ["ob.", "hob."])
ins("oboe-damore", "Oboe d'Amore", "Oboes d'Amore", "Ob. d'Am.", "Ob. d'Am.", "woodwind",
    ["oboe d'amore", "oboe damore", "oboe d amore", "hautbois d'amour", "liebesoboe", "obo d'amore"])
ins("english-horn", "English Horn", "English Horns", "E. Hn.", "E. Hns.", "woodwind",
    ["english horn", "english horns", "cor anglais", "corno inglese", "corni inglesi", "englischhorn", "englisch horn", "englisches horn",
     "corno ingles", "corne ingles", "engelse hoorn", "althobo", "engelsk horn", "engelskhorn", "engelska hornet", "engelski rog", "anglicky roh", "rozhok angliyskiy"],
    ["e. hn.", "c. a.", "c. i.", "cor. ing.", "e. h.", "engl. hn."])
ins("bass-oboe", "Bass Oboe", "Bass Oboes", "B. Ob.", "B. Obs.", "woodwind",
    ["bass oboe", "baritone oboe", "oboe basso", "heckelphone", "heckelphon"])
ins("clarinet", "Clarinet", "Clarinets", "Cl.", "Cls.", "woodwind",
    ["clarinet", "clarinets", "clarinetto", "clarinetti", "klarinette", "klarinetten", "clarinette", "clarinettes", "clarinete", "clarinetes",
     "clarineta", "clarinete ", "klarinet", "klarinetter", "klarinett", "klarinety", "klarnet"], ["cl.", "kl.", "clar.", "klar."])
ins("eb-clarinet", "E♭ Clarinet", "E♭ Clarinets", "E♭ Cl.", "E♭ Cls.", "woodwind",
    ["eb clarinet", "clarinetto piccolo", "es klarinette", "petite clarinette"])
ins("bass-clarinet", "Bass Clarinet", "Bass Clarinets", "B. Cl.", "B. Cls.", "woodwind",
    ["bass clarinet", "bass clarinets", "clarinetto basso", "bassklarinette", "clarinette basse", "clarinete bajo", "clarinete baixo",
     "basklarinet", "bassklarinett"])
ins("contrabass-clarinet", "Contrabass Clarinet", "Contrabass Clarinets", "Cb. Cl.", "Cb. Cls.", "woodwind",
    ["contrabass clarinet", "clarinetto contrabbasso", "kontrabassklarinette"])
ins("bassoon", "Bassoon", "Bassoons", "Bsn.", "Bsns.", "woodwind",
    ["bassoon", "bassoons", "fagotto", "fagotti", "fagott", "fagotte", "basson", "bassons", "fagot", "fagotes", "fagote", "fagotten",
     "fagotter", "fagoty", "fagoty"], ["bsn.", "fag.", "fgt.", "fa.", "fg.", "bsson."])
ins("contrabassoon", "Contrabassoon", "Contrabassoons", "Cbsn.", "Cbsns.", "woodwind",
    ["contrabassoon", "contra bassoon", "double bassoon", "contrafagotto", "contra-fagotto", "controfagotto", "kontrafagott", "contrebasson",
     "contrafagot", "contrafagote", "contrafagott", "kontrafagot"])
ins("soprano-sax", "Soprano Saxophone", "Soprano Saxophones", "S. Sax.", "S. Saxs.", "woodwind",
    ["soprano saxophone", "soprano sax", "sax soprano", "sassofono soprano", "sopransaxophon", "sopraansaxofoon", "sopransaksofon"])
ins("alto-sax", "Alto Saxophone", "Alto Saxophones", "A. Sax.", "A. Saxs.", "woodwind",
    ["alto saxophone", "alto sax", "sax alto", "sassofono alto", "contralto saxophone", "altsaxophon", "alt-saxofoon", "altsaksofon", "saksofon altowy"])
ins("tenor-sax", "Tenor Saxophone", "Tenor Saxophones", "T. Sax.", "T. Saxs.", "woodwind",
    ["tenor saxophone", "tenor sax", "sax tenor", "sassofono tenore", "tenorsaxophon", "tenor-saxofoon", "tenorsaksofon"])
ins("baritone-sax", "Baritone Saxophone", "Baritone Saxophones", "Bar. Sax.", "Bar. Saxs.", "woodwind",
    ["baritone saxophone", "baritone sax", "sax baryton", "sassofono baritono", "baritonsaxophon", "baritonsaxofoon", "barytonsaksofon"])
ins("bass-sax", "Bass Saxophone", "Bass Saxophones", "B. Sax.", "B. Saxs.", "woodwind", ["bass saxophone", "bass sax", "bassesaxophon"])
ins("recorder", "Recorder", "Recorders", "Rec.", "Recs.", "woodwind",
    ["recorder", "recorders", "flauto dolce", "flauti dolci", "blockflote", "blockfloten", "flute a bec", "flauta dulce", "flauta de bisel", "blokfluit", "blokkfloyte", "blockflojt"])

# ---------- Brass ----------
ins("horn", "Horn", "Horns", "Hn.", "Hns.", "brass",
    ["horn", "horns", "french horn", "french horns", "corno", "corni", "cor", "cors", "cor d'harmonie", "cors d'harmonie", "trompa", "trompas",
     "hoorn", "hoorns", "waldhorn", "waldhorner", "horn ", "horn i f", "lesny rog", "waltornia", "valtovna", "valtogny", "valtorna"],
    ["hn.", "cor.", "hrn.", "hnr.", "cor", "hns."])
ins("wagner-tuba", "Wagner Tuba", "Wagner Tubas", "Wag. Tb.", "Wag. Tbs.", "brass",
    ["wagner tuba", "wagner tubas", "tuben", "tenortuba", "basstuba wagner"])
ins("trumpet", "Trumpet", "Trumpets", "Tpt.", "Tpts.", "brass",
    ["trumpet", "trumpets", "tromba", "trombe", "trompete", "trompeten", "trompette", "trompettes", "trompeta", "trompetas", "trompete pt",
     "trompet", "trompeter", "trompet ", "trabka", "trabki", "trubka", "truba", "clarino", "clarini"],
    ["tpt.", "tr.", "trp.", "tpts.", "trpts."])
ins("bass-trumpet", "Bass Trumpet", "Bass Trumpets", "B. Tpt.", "B. Tpts.", "brass",
    ["bass trumpet", "tromba bassa", "basstrompete", "trompette basse"])
ins("cornet", "Cornet", "Cornets", "Cnt.", "Cnts.", "brass",
    ["cornet", "cornets", "cornetta", "cornette", "cornett", "corneta", "cornet a pistons", "cornetti a pistoni", "piston", "pistons", "kornett", "kornet"],
    ["cnt.", "pist.", "crt."])
ins("flugelhorn", "Flugelhorn", "Flugelhorns", "Flghn.", "Flghns.", "brass",
    ["flugelhorn", "flugelhorns", "flicorno", "bugle", "bugles", "bugle a pistons", "fiscorno"])
ins("trombone", "Trombone", "Trombones", "Tbn.", "Tbns.", "brass",
    ["trombone", "trombones", "tromboni", "posaune", "posaunen", "trombones fr", "trombon", "trombones es", "trombone ", "tromboner", "puzon", "pozycja puzon"],
    ["tbn.", "pos.", "trb.", "tbni.", "tbns.", "trbn."])
ins("alto-trombone", "Alto Trombone", "Alto Trombones", "A. Tbn.", "A. Tbns.", "brass",
    ["alto trombone", "trombone alto", "alttrombone", "altposaune", "trombone alto es"])
ins("tenor-trombone", "Tenor Trombone", "Tenor Trombones", "T. Tbn.", "T. Tbns.", "brass",
    ["tenor trombone", "tenor trombones", "trombone tenore", "trombone tenor", "tenorposaune"])
ins("bass-trombone", "Bass Trombone", "Bass Trombones", "B. Tbn.", "B. Tbns.", "brass",
    ["bass trombone", "bass trombones", "trombone basso", "trombone baixo", "bassposaune", "basstrombone", "trombone basse", "bastrombone"])
ins("contrabass-trombone", "Contrabass Trombone", "Contrabass Trombones", "Cb. Tbn.", "Cb. Tbns.", "brass", ["contrabass trombone", "kontrabassposaune"])
ins("cimbasso", "Cimbasso", "Cimbassi", "Cimb.", "Cimb.", "brass", ["cimbasso", "cimbassi"])
ins("euphonium", "Euphonium", "Euphoniums", "Euph.", "Euphs.", "brass",
    ["euphonium", "euphoniums", "euphonio", "bombardino", "baryton", "baritone horn", "tenorhorn", "bariton"], ["euph.", "euph. bu."])
ins("baritone", "Baritone", "Baritones", "Bar.", "Bars.", "brass", ["baritone", "baritones"])
ins("tuba", "Tuba", "Tubas", "Tba.", "Tbas.", "brass",
    ["tuba", "tubas", "tube", "basstuba", "bass tuba", "kontrabasstuba", "contrabass tuba", "tuben bass"], ["tba.", "tu.", "tb."])
ins("ophicleide", "Ophicleide", "Ophicleides", "Oph.", "Ophs.", "brass", ["ophicleide", "oficleide", "ophikleide", "ophicleide "])
ins("natural-horn-historical", "Horn", "Horns", "Hn.", "Hns.", "brass", [])

# ---------- Percussion ----------
ins("timpani", "Timpani", "Timpani", "Timp.", "Timp.", "percussion",
    ["timpani", "timpano", "timbales", "timbales classiques", "pauke", "pauken", "pauker", "pukor", "kotly", "timbale", "timbalen"],
    ["timp.", "pk.", "tim."])
ins("percussion", "Percussion", "Percussion", "Perc.", "Perc.", "percussion",
    ["percussion", "percussions", "percussione", "percussioni", "schlagzeug", "schlagwerk", "percusion", "percussao", "percussie", "perkusjon",
     "slagverk", "perkusja", "perkuse", "udarnyye"], ["perc.", "perc"])
ins("snare", "Snare Drum", "Snare Drums", "Sn. Dr.", "Sn. Drs.", "percussion",
    ["snare drum", "snare drums", "snare", "side drum", "tamburo", "tamburo militare", "tamburo piccolo", "tamburo rullante", "caisse claire",
     "kleine trommel", "ruhrtrommel", "militartrommel", "caja", "caja clara", "caixa", "caixa clara", "kleine trom", "skarptromme", "virveltrumma",
     "werbel", "maly buben"], ["sn. dr.", "rull.", "tamb. milit.", "sd"])
ins("bass-drum", "Bass Drum", "Bass Drums", "B. Dr.", "B. Drs.", "percussion",
    ["bass drum", "bass drums", "gran cassa", "grancassa", "grosse caisse", "grosse trommel", "bombo", "grote trom", "stortromme", "stora trumman",
     "basdrum", "buben velky"], ["b. dr.", "bd", "g.c.", "g. c.", "gc", "gr. tr."])
ins("concert-bass-drum", "Concert Bass Drum", "Concert Bass Drums", "Con. BD", "Con. BD", "percussion",
    ["concert bass drum", "grosse caisse de concert", "concert bas-drum"])
ins("cymbals", "Cymbals", "Cymbals", "Cym.", "Cym.", "percussion",
    ["cymbals", "cymbal", "piatti", "piatto", "becken", "cymbales", "platillos", "pratos", "bekkens", "cimbaler", "bciner", "talerze"])
ins("suspended-cymbal", "Suspended Cymbal", "Suspended Cymbals", "Susp. Cym.", "Susp. Cym.", "percussion",
    ["suspended cymbal", "piatto sospeso", "hangebecken", "cymbale suspendue"])
ins("triangle", "Triangle", "Triangles", "Trgl.", "Trgls.", "percussion",
    ["triangle", "triangles", "triangolo", "triangoli", "triangel", "triangulo", "triangulo ", "trojkat"], ["trgl.", "tri."])
ins("tambourine", "Tambourine", "Tambourines", "Tamb.", "Tambs.", "percussion",
    ["tambourine", "tambourines", "tamburello", "tamburino", "tambourino", "tamburin", "tambour de basque", "pandereta", "pandeiro", "tamboerijn",
     "tamburin ", "bebnem"], ["tamb."])
ins("glockenspiel", "Glockenspiel", "Glockenspiels", "Glk.", "Glk.", "percussion",
    ["glockenspiel", "campanelli", "jeu de timbres", "carillon glockenspiel"], ["glk.", "glock.", "camp."])
ins("xylophone", "Xylophone", "Xylophones", "Xyl.", "Xyl.", "percussion",
    ["xylophone", "xilofono", "xylophon", "xylofoon", "xylofon", "ksylofon"], ["xyl."])
ins("marimba", "Marimba", "Marimbas", "Mrm.", "Mrm.", "percussion", ["marimba", "marimbas", "marimba (grand staff)"])
ins("vibraphone", "Vibraphone", "Vibraphones", "Vib.", "Vib.", "percussion", ["vibraphone", "vibrafono", "vibraphon", "vibrafoon", "vibrafon"])
ins("tubular-bells", "Tubular Bells", "Tubular Bells", "Tub. Bells", "Tub. Bells", "percussion",
    ["tubular bells", "campane", "campane tubolari", "rohrenglocken", "cloches tubulaires", "campanas tubulares", "buisklokken"])
ins("bells", "Bells", "Bells", "Bells", "Bells", "percussion", ["bells", "cloches", "glocken", "campanas", "sinos", "klokken", "klokker"])
ins("chimes", "Chimes", "Chimes", "Chm.", "Chm.", "percussion", ["chimes"])
ins("crotales", "Crotales", "Crotales", "Crot.", "Crot.", "percussion", ["crotales", "crotali", "antieke zimbeln", "zimbeln"])
ins("celesta-p", "Celesta", "Celestas", "Cel.", "Cel.", "keyboard",
    ["celesta", "celeste", "celesta ", "celesta"], ["cel."])
ins("tam-tam", "Tam-tam", "Tam-tams", "Tam-t.", "Tam-t.", "percussion", ["tam-tam", "tam tam", "tamtam", "gong", "gongen"])
ins("castanets", "Castanets", "Castanets", "Cast.", "Cast.", "percussion",
    ["castanets", "castagnette", "nacchere", "kastagnetten", "castagnettes", "castanuelas", "castanholas", "kastanjetten"])
ins("wood-block", "Wood Block", "Wood Blocks", "Wd. Bl.", "Wd. Bls.", "percussion", ["wood block", "wood blocks", "blocchi di legno", "holzblock"])
ins("temple-block", "Temple Block", "Temple Blocks", "Tmp. Bl.", "Tmp. Bls.", "percussion", ["temple block", "temple blocks"])
ins("claves", "Claves", "Claves", "Clv.", "Clv.", "percussion", ["claves", "clavi"])
ins("maracas", "Maracas", "Maracas", "Mar.", "Mar.", "percussion", ["maracas"])
ins("guiro", "Guiro", "Guiros", "Gui.", "Gui.", "percussion", ["guiro"])
ins("shaker", "Shaker", "Shakers", "Sh.", "Sh.", "percussion", ["shaker"])
ins("cowbell", "Cowbell", "Cowbells", "Cwb.", "Cwb.", "percussion", ["cowbell", "cowbells", "campanaccio", "almglocke"])
ins("bongos", "Bongos", "Bongos", "Bon.", "Bon.", "percussion", ["bongos", "bongo"])
ins("congas", "Congas", "Congas", "Cga.", "Cga.", "percussion", ["congas", "conga", "tumbadora"])
ins("drum-kit", "Drum Kit", "Drum Kits", "Dr. Kit", "Dr. Kit", "percussion",
    ["drum kit", "drum set", "drumset", "drum kits", "batteria", "schlagzeug set", "batterie", "bateria", "drumstel"])
ins("anvil", "Anvil", "Anvils", "Anv.", "Anv.", "percussion", ["anvil", "anvils", "incudine", "amboss", "enclume", "yunque", "aambeeld"])
ins("sleigh-bells", "Sleigh Bells", "Sleigh Bells", "Sl. Bells", "Sl. Bells", "percussion",
    ["sleigh bells", "sonagli", "schellen", "grelots", "cascabeles"])
ins("jingles", "Jingles", "Jingles", "Jing.", "Jing.", "percussion", ["jingles"])
ins("thunder-machine", "Thunder Machine", "Thunder Machines", "Thnd. Mch.", "Thnd. Mch.", "percussion", ["thunder machine", "donnermaschine"])
ins("wind-machine", "Wind Machine", "Wind Machines", "Wnd. Mch.", "Wnd. Mch.", "percussion", ["wind machine", "windmaschine", "eolifono"])
ins("whip", "Whip", "Whips", "Whip", "Whip", "percussion", ["whip", "frusta", "holzklapper"])
ins("ratchet", "Ratchet", "Ratchets", "Rat.", "Rat.", "percussion", ["ratchet", "raganella", "ratsche", "crecelle", "carraca"])
ins("cannon", "Cannon", "Cannons", "Can.", "Can.", "percussion", ["cannon", "cannons", "cannone", "kanone"])
ins("tamtam2", "", "", "", "", "", [])
I[:] = [x for x in I if x["en"]]
ins("tabor", "Tabor", "Tabors", "Tab.", "Tab.", "percussion", ["tabor", "tamburo provenzale", "tambourin"])
ins("roto-toms", "Roto-Toms", "Roto-Toms", "Roto", "Roto", "percussion", ["roto-toms", "rototoms"])
ins("timbales-latin", "Timbales", "Timbales", "Timb.", "Timb.", "percussion", [])

# ---------- Keyboard / plucked ----------
ins("piano", "Piano", "Pianos", "Pno.", "Pno.", "keyboard",
    ["piano", "pianoforte", "klavier", "pianoforte ", "fortepiano", "forte piano"], ["pno.", "pf.", "pno"])
ins("grand-piano", "Grand Piano", "Grand Pianos", "Pno.", "Pno.", "keyboard", ["grand piano", "pianoforte a coda", "flugel"])
ins("harpsichord", "Harpsichord", "Harpsichords", "Hpschd.", "Hpschd.", "keyboard",
    ["harpsichord", "clavicembalo", "cembalo", "cembalo ", "clavecin", "clavecin ", "clave", "clavicembalo ", "kielflugel", "cravo", "klavecimbel", "cembalo it"])
ins("organ", "Organ", "Organs", "Org.", "Org.", "keyboard",
    ["organ", "organo", "orgel", "orgue", "orgao", "orgel ", "organy", "varhany"], ["org."])
ins("accordion", "Accordion", "Accordions", "Acc.", "Acc.", "keyboard",
    ["accordion", "fisarmonica", "akkordeon", "accordeon", "acordeon", "acordeao", "trekkspill"])
ins("harp", "Harp", "Harps", "Hp.", "Hps.", "plucked",
    ["harp", "harps", "arpa", "arpe", "harfe", "harfen", "harpe", "harpes", "harpa", "harpas", "harp ", "harper"], ["hp.", "hrp.", "arpa"])
ins("guitar", "Guitar", "Guitars", "Gtr.", "Gtrs.", "plucked",
    ["guitar", "guitars", "chitarra", "chitarre", "gitarre", "guitare", "guitarra", "gitaar", "gitar", "gitara", "kytara"], ["gtr.", "git."])
ins("electric-guitar", "Electric Guitar", "Electric Guitars", "El. Gtr.", "El. Gtrs.", "plucked",
    ["electric guitar", "chitarra elettrica", "e-gitarre", "guitare electrique", "guitarra electrica", "guitarra eletrica", "elektrische gitaar"], ["el. gtr.", "el. git."])
ins("bass-guitar", "Bass Guitar", "Bass Guitars", "B. Gtr.", "B. Gtrs.", "plucked",
    ["bass guitar", "basso elettrico", "e-bass", "guitare basse", "bajo electrico", "baixo eletrico", "bas-gitaar", "basgitaar"], ["b. gtr.", "bs. git."])
ins("lute", "Lute", "Lutes", "Lt.", "Lt.", "plucked", ["lute", "liuto", "laute", "luth", "laud", "alaude", "luit"])
ins("mandolin", "Mandolin", "Mandolins", "Mand.", "Mand.", "plucked", ["mandolin", "mandolino", "mandoline", "mandolina", "mandoline "])
ins("banjo", "Banjo", "Banjos", "Bj.", "Bj.", "plucked", ["banjo"])
ins("bagpipes", "Bagpipes", "Bagpipes", "Bagp.", "Bagp.", "woodwind",
    ["bagpipes", "bagpipe", "cornamusa", "zampogna", "dudelsack", "cornemuse", "gaita", "doedelzak", "sekke pipe"], ["cnm.", "bagp."])

# ---------- Strings ----------
ins("violin", "Violin", "Violins", "Vln.", "Vlns.", "strings",
    ["violin", "violins", "violino", "violini", "violino principale", "geige", "geigen", "violine", "violinen", "violon", "violons",
     "violin ", "violines", "violino pt", "violinos", "viool", "violen", "fiolin", "fioliner", "fiol", "fioler", "housle", "skrzypce", "skripka"],
    ["vln.", "vl.", "vlns.", "vn.", "vlns", "viol."])
ins("viola", "Viola", "Violas", "Vla.", "Vlas.", "strings",
    ["viola", "violas", "viole", "bratsche", "bratschen", "alto", "altos", "violas ", "altviool", "altviolen", "bratsj", "bratsjer", "altfiol", "altfioler",
     "altowka", "viola alt", "alt viol"],
    ["vla.", "vle.", "vlas.", "br.", "alt."])
ins("cello", "Violoncello", "Violoncellos", "Vc.", "Vcs.", "strings",
    ["violoncello", "violoncellos", "violoncelli", "cello", "cellos", "celli", "violoncell", "violoncelles", "violoncelle", "violoncelo", "violoncelos",
     "violoncel ", "violoncelli ", "celloer", "celloi", "wiolonczela", "violonczela", "violonchel"],
    ["vc.", "vlc.", "vcs.", "vlcs.", "vlcs", "celli", "vcl."])
ins("double-bass", "Contrabass", "Contrabasses", "Cb.", "Cbs.", "strings",
    ["contrabass", "contrabasses", "double bass", "double basses", "contrabbasso", "contrabbassi", "contrabasso", "basso", "bassi", "kontrabass", "kontrabasse",
     "contrebasse", "contrebasses", "contrabajo", "contrabajos", "contrabaixo", "contrabaixos", "contrabas", "contrabassen", "kontrabasser", "kontrabas",
     "kontrabasy", "kontrabas pl"],
    ["cb.", "cbs.", "db.", "c. b.", "kb.", "k. b.", "bs.", "c.b."])
ins("strings", "Strings", "Strings", "Str.", "Str.", "strings",
    ["strings", "string orchestra", "archi", "streicher", "cordes", "cuerdas", "cordas", "strijkers", "strenger", "smyczki", "smyccove"])
ins("viola-damore", "Viola d'Amore", "Violas d'Amore", "Vla. d'Am.", "Vla. d'Am.", "strings", ["viola d'amore", "viola damore"])
ins("viol", "Viol", "Viols", "Vl.", "Vls.", "strings", ["viol", "viola da gamba", "gambe", "viole da gamba"])

# ---------- Voices ----------
ins("soprano", "Soprano", "Sopranos", "S.", "S.", "voice", ["soprano", "sopranos", "soprani", "sopran"], ["s.", "sop."])
ins("mezzo", "Mezzo-Soprano", "Mezzo-Sopranos", "Mzs.", "Mzs.", "voice",
    ["mezzo-soprano", "mezzo soprano", "mezzosoprano", "mezzo", "mezzosoprano ", "mevrouw"], ["mzs.", "mz."])
ins("alto-voice", "Alto", "Altos", "A.", "A.", "voice", ["contralto", "contralti", "alt", "alto voice"])
ins("tenor", "Tenor", "Tenors", "T.", "T.", "voice", ["tenor", "tenors", "tenore", "tenori", "tenor ", "tenorer"], ["t.", "ten."])
ins("baritone-voice", "Baritone", "Baritones", "Bar.", "Bars.", "voice", ["baritono", "bariton"])
ins("bass-voice", "Bass", "Basses", "B.", "B.", "voice", ["basso voice", "basse", "bajo", "basso cantante"])
ins("voice", "Voice", "Voices", "Vo.", "Vo.", "voice", ["voice", "voices", "voce", "voci", "stimme", "voix", "voz", "stem"])
ins("choir", "Choir", "Choirs", "Ch.", "Ch.", "voice",
    ["choir", "chorus", "coro", "cori", "chor", "choeur", "coro es", "koor", "kor", "chur"])
ins("boy-soprano", "Boy Soprano", "Boy Sopranos", "Boy S.", "Boy S.", "voice", ["boy soprano", "garcon soprano", "knabensopran", "soprano ragazzo"])
ins("band", "Band", "Bands", "Band", "Band", "other", ["band", "banda", "musique de scene", "buhnenmusik", "banda sul palco"])

# fix viola: "alto" is French viola; but alto is also voice. Context handled by family detection at part level.

# keys
keys = {
    "germanFlat": ["es", "as", "des", "ges", "ces", "fes", "heses", "eses", "asas"],
    "germanSharp": ["fis", "cis", "gis", "dis", "ais", "eis", "his"],
    "germanH": ["h"],
    "latin": {"do": "C", "re": "D", "mi": "E", "fa": "F", "sol": "G", "la": "A", "si": "B", "ut": "C"},
    "flatWords": ["bemolle", "bemol", "bemollis", "flat", "bemoller"],
    "sharpWords": ["diesis", "diesi", "diese", "sharp", "diez", "sustido", "kruis", "kryss"],
    "inWords": ["in", "en", "em", "i"],
    "noteNames": {
        "latin": {}
    }
}

# key letters in each language -> English
keyLetters = {
    "c": "C", "d": "D", "e": "E", "f": "F", "g": "G", "a": "A", "b": "B",
    "do": "C", "ut": "C", "re": "D", "mi": "E", "fa": "F", "sol": "G", "la": "A", "si": "B"
}

connectors = {
    "and": ["and", "e", "ed", "und", "et", "y", "en nl", "og", "och", "en da", "a", "i pl", "i cz"],
    "or": ["or", "o", "oppure", "oder", "ou", "of", "eller", "lub"],
    "solo": ["solo", "soli", "principale", "solista", "solist", "soliste", "solistisch", "concertante"],
    "englishSolo": "Solo"
}

numbers = {
    "roman": ["i", "ii", "iii", "iv", "v", "vi", "vii", "viii", "ix", "x", "xi", "xii"],
    "ordinal": ["1st", "2nd", "3rd", "1o", "2o", "1er", "2e", "3e", "1re", "1a", "2a", "erste", "zweite"]
}

# title patterns that mean the strings are solo/chamber -> no ensemble
titlePatterns = [
    # string quartet
    r"string\s+quartet", r"string\s*quartett?e?", r"streichquartett", r"quatuor\s+(?:a|à)\s+cordes", r"quartetto\s+(?:d['’]?\s*archi|per\s+archi|di\s+archi)",
    r"cuarteto\s+de\s+cuerdas?", r"quarteto\s+de\s+cordas", r"strijkkwartet", r"strykekvartett", r"str[aå]kkvartett", r"strygekvartet",
    r"kwartet\s+smyczkowy", r"smyccovy\s+kvartet", r"strunnyj\s+kvartet", r"quartetto\s+d\s+archi",
    # solo violin
    r"solo\s+violin", r"violin\s+solo", r"violino\s+solo", r"solo\s+violino", r"violine\s+solo", r"solo\s*[- ]?\s*violine", r"violon\s+seul", r"seul\s+violon",
    r"solo\s+de\s+viol[ií]n", r"viol[ií]n\s+solo", r"violino\s+solo", r"solo\s+viool", r"fiolin\s+solo", r"soloviolin",
    # solo viola
    r"solo\s+viola", r"viola\s+solo", r"bratsche\s+solo", r"solo\s+bratsche", r"alto\s+seul", r"viola\s+sola", r"solo\s+de\s+viola",
    # solo cello
    r"solo\s+cello", r"cello\s+solo", r"solo\s+violoncello", r"violoncello\s+solo", r"solo\s+violoncelle", r"violoncelle\s+seul",
    r"violoncelo\s+solo", r"solo\s+de\s+violonchelo", r"violonchelo\s+solo", r"solo\s+violoncel", r"solocello",
    # solo bass
    r"solo\s+(?:double\s+)?bass\b", r"(?:double\s+)?bass\s+solo", r"kontrabass\s+solo", r"solo\s+kontrabass", r"contrabbasso\s+solo",
    r"contrabasso\s+solo", r"contrebasse\s+seul", r"solo\s+contrebasse", r"contrabajo\s+solo", r"contrabaixo\s+solo",
]

data = {
    "_comment": "MXL Translator instrument table. Edit freely; keys are matched case- and accent-insensitively. "
                "'names' are full instrument names in any supported language, 'abbrs' are abbreviations. "
                "'phrases' are exact whole-label overrides (highest priority). 'contextAbbrs' are ambiguous abbreviations only translated "
                "when the part's instrument is the given one. 'soloTitlePatterns' are regexes (case-insensitive) that, if found in the title or filename, keep all strings solo.",
    "instruments": I,
    "phrases": {},
    "directionPhrases": {},
    "contextAbbrs": [
        {"abbr": "Cl.", "instrument": "bells", "to": "Bells", "whenPartNameContains": ["cloche", "bell", "campane", "glocke", "campana"]},
        {"abbr": "Cn.", "instrument": "horn", "to": "Hn.", "whenPartNameContains": ["horn", "corno", "cor ", "trompa", "hoorn"]},
        {"abbr": "Bs.", "instrument": "double-bass", "to": "Cb.", "whenPartNameContains": ["bass", "bassi", "contrabass", "kontrabass"]},
        {"abbr": "Alt.", "instrument": "viola", "to": "Vla.", "whenPartNameContains": ["alto", "viola", "bratsch"]},
        {"abbr": "C. A.", "instrument": "english-horn", "to": "E. Hn.", "whenPartNameContains": ["cor anglais", "english horn"]},
        {"abbr": "Tr.", "instrument": "trumpet", "to": "Tpt.", "whenPartNameContains": ["trombe", "tromba", "trumpet", "tromp"]},
        {"abbr": "Cor.", "instrument": "horn", "to": "Hn.", "whenPartNameContains": ["corn", "horn", "trompa", "hoorn"]},
        {"abbr": "A. Vln.", "instrument": "viola", "to": "Vla.", "whenPartNameContains": ["altvio", "viola"]},
        {"abbr": "Ca. Bsn.", "instrument": "double-bass", "to": "Cb.", "whenPartNameContains": ["contrabas", "kontrabas"]}
    ],
    "soloTitlePatterns": titlePatterns,
    "soloPartWords": ["solo", "soli", "principale", "solista", "solist", "soliste", "seul", "sola", "concertante"],
    "translationOverridesForSolo": {"violino principale": "Solo Violin", "v. p.": "Solo Vln."}
}
json.dump(data, open('/workspace/mxl_translator_proj/data/instrument-translations.json', 'w', encoding='utf-8'), ensure_ascii=False, indent=2)
print(len(I), "instruments")
