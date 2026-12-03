# BinCompare

A GUI tool for comparing and editing two binary files side by side, with dark and light themes. It works on any file, whatever the extension.

**[Download BinCompare.exe](https://github.com/Real-Sid/BinCompare/releases/latest/download/BinCompare.exe)** (latest release, Windows 10/11) or see [all releases](https://github.com/Real-Sid/BinCompare/releases).

`BinCompare.exe` is a small native Windows program. It needs no browser, no installer and no extra runtime: it uses the .NET Framework that is already part of Windows 10 and 11. Everything runs locally and offline.

## Screenshots

Dark theme:

![BinCompare comparing two files, dark theme](docs/dark.png)

Light theme:

![BinCompare comparing two files, light theme](docs/light.png)

Edit mode, with a typed change in file A and a selected range in file B:

![BinCompare in edit mode with a selection](docs/editing.png)

Checksums and hashes:

![Checksums and hashes window](docs/checksums.png)

## Features

- Side-by-side hex + ASCII view of file A and file B, with changed bytes highlighted
- Difference list with offset, length and a byte preview; click to jump
- Overview strip showing where the differences sit across the whole file
- Byte inspector: u8 / i8 / u16 / i16 / u32 / i32 / float / binary for A and B
- Edit mode: click a byte and type hex digits
- Select a range by dragging or Shift+click; copy it as hex, paste hex, or fill it with a value
- Copy a difference block or a selected range from A to B or B to A, or copy all differences at once
- Patches: save the differences as a small text patch, then apply it to another file. Each block is checked against the expected original bytes before anything is written
- Checksums and hashes: CRC32, MD5, SHA-1, SHA-256 and 8/16-bit sums for both files and for the current selection
- Reload both files from disk (F5)
- Undo / redo, and Save As (suggests a new file name so originals are not overwritten)
- Find hex bytes or text: next, previous and match count
- Replace and Replace All, same length only so the file size never changes; Replace All is reverted by one Undo
- Go to offset, export the difference list as CSV
- Size and CRC32 for each file
- Dark and light themes (remembered between runs)

BinCompare does **not** correct any checksums stored inside a file. If the file you edit carries its own checksum, correct it with the appropriate tool afterwards.

## Running

- Run `BinCompare.exe`, then drop two files on the window or use the Open buttons.
- Or pass the files on the command line: `BinCompare.exe stock.bin modified.bin`

## Keyboard

| Key | Action |
| --- | --- |
| F8 / N | Next difference |
| F7 / P | Previous difference |
| F2 | Toggle edit mode |
| Alt+Right / Alt+Left | Copy current block A → B / B → A |
| Ctrl+Z / Ctrl+Y | Undo / redo |
| Ctrl+C / Ctrl+V | Copy selection as hex / paste hex at the cursor (paste needs edit mode) |
| Ctrl+A | Select everything |
| Shift+click or drag | Select a range |
| F5 | Reload both files from disk |
| Ctrl+G | Go to offset |
| Enter / Shift+Enter in the Find box | Find next / find previous |
| Enter in the Replace box | Replace the match at the cursor |
| PgUp / PgDn / arrows | Scroll (arrows move the cursor in edit mode) |
| Shift+wheel | Scroll sideways when the window is narrower than the hex view |

## Building

The whole program is one file, `src/BinCompare.cs`, compiled with the C# compiler that ships with Windows, so no SDK or Visual Studio is needed:

```powershell
powershell -ExecutionPolicy Bypass -File src\build.ps1
```

Developer options: `--dark` / `--light` force a theme, `--shot out.png` saves a screenshot and exits, `--selftest out.txt` runs a short edit/undo/find check and exits.

## Licence

MIT — see [LICENSE](LICENSE).
