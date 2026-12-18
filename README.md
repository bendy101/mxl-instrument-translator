# MXL Translator

Translates instrument names in MusicXML files (Italian, German, French, Spanish, Portuguese, Dutch,
Norwegian/Swedish/Danish, Czech/Polish and others) into English so that **NotePerformer** recognises them
in **Dorico**, and marks orchestral string parts as **sections** (adds `<ensemble/>`) so NotePerformer plays
them as a section rather than a solo instrument.

- Handles `.mxl` (compressed), `.musicxml` and `.xml` files, and whole folders.
- Originals are never changed. Translated copies are written to a `translated` folder next to each file.
- Uses a built-in, editable translation table (`instrument-translations.json`), no online translation.

## Using it (window)

1. Open **MXL Translator** (Windows: `MXL Translator.exe`; Mac: `MXL Translator.app`).
2. Drag `.mxl` / `.musicxml` files or a folder onto the window, or use **Add files…** / **Add folder…**.
   - Windows: you can also drag files or a folder onto the .exe icon, or use **Add to Windows 'Send to' menu** and then right-click files → *Send to* → *MXL Translator*.
   - Mac: you can also drag files or a folder onto the app icon.
3. Click **Translate**. The log lists every change.
4. Import the files from the `translated` folder into Dorico.

Options: *Include subfolders*, *Translate instrument-change directions* (text like "muta in Clarinetto in La" inside the music), *Strings → sections*.

**Edit translation table** opens (and creates, if missing) `instrument-translations.json` next to the program.
If that file exists it is used instead of the built-in table, so you can add or change names yourself.

## Command line

    "MXL Translator" --cli <file-or-folder> [...] [--subfolders] [--no-directions] [--no-sections]
                     [--no-overwrite] [--out-folder NAME] [--log FILE] [--quiet]

## String section rules

Every string part (violin, viola, cello, double bass) gets `<ensemble/>`, unless:

- the score title / movement title says it is a solo or chamber work, e.g. "String Quartet",
  "Streichquartett", "Quatuor à cordes", "Solo Cello", "Violino solo" (see `soloTitlePatterns`), or
- the part's own name says solo, e.g. "Solo Violin", "Violoncello 2 solo".

A title such as "Solo Cello, Oboe & String Orchestra" still gets section strings.

## Mac: first launch

The Mac app is not signed or notarised by Apple. The first time, right-click the app → **Open** → **Open**.
If macOS says the app is damaged, run this in Terminal:

    xattr -dr com.apple.quarantine "/path/to/MXL Translator.app"
    chmod +x "/path/to/MXL Translator.app/Contents/MacOS/MXL Translator"

Use the arm64 zip for Apple Silicon Macs (M1/M2/M3/M4) and the x64 zip for Intel Macs.

## Building from source

Needs the .NET 8 SDK.

    dotnet publish src/MxlTranslator.App/MxlTranslator.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true

Replace `win-x64` with `osx-arm64`, `osx-x64` or `linux-x64`. On macOS, copy the output into an .app bundle
(binary plus the `lib*.dylib` files in `Contents/MacOS`).
