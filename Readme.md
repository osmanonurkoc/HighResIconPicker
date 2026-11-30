# HighResIconPicker

[![Download Latest Release](https://img.shields.io/badge/Download-Latest_Release-2ea44f?style=for-the-badge&logo=github&logoColor=white)](https://github.com/osmanonurkoc/HighResIconPicker/releases/latest)

![License](https://img.shields.io/badge/license-MIT-blue.svg)
![Platform](https://img.shields.io/badge/platform-Windows-0078D4.svg)
![Runtime](https://img.shields.io/badge/.NET-10.0%2B-512BD4.svg)
![Downloads](https://img.shields.io/github/downloads/osmanonurkoc/HighResIconPicker/total)
![Release](https://img.shields.io/github/v/release/osmanonurkoc/HighResIconPicker)

Windows' built-in folder icon picker still traps large icon libraries inside a tiny 32×32 dialog with no scaling, no contrast options, and no way to organize icons. Scrolling through 400+ icons in an `.icl` pack shouldn't feel like squinting at a postage stamp.

**HighResIconPicker** is a lightweight, zero-dependency Windows utility built with C# and .NET 10 that lets you browse `.icl`, `.dll`, `.exe`, `.mun`, and `.ico` libraries at up to **256×256**, organize index-only packs with local tags, and apply icons to any folder cleanly through the official Windows Shell API.

![User Interface](./screenshot.png)

## Features

- **High-Resolution Extraction (Up to 256×256):** Uses Win32 `PrivateExtractIconsW` to render crisp, full-resolution icons from `.icl` (both 32/64-bit PE and legacy 16-bit NE archives), `.dll`, `.exe`, `.mun`, `.ico`, `.cpl`, and `.ocx` files.
- **Smooth Virtualized Grid:** On-demand batched extraction with an LRU bitmap cache keeps scrolling responsive and memory usage low, even in libraries with hundreds of high-res icons.
- **Live Zoom & Contrast Backgrounds:** Scale thumbnails dynamically between **48 px and 256 px**, and switch between **System**, **Dark**, **Light**, and **Checkerboard** backgrounds so white or dark glyphs never disappear.
- **Native Folder Application & Instant Refresh:** Applies icons via `SHGetSetFolderCustomSettings` (handling `desktop.ini` and folder attributes properly), normalizes `.mun` system libraries to their `System32` counterparts, and triggers `SHChangeNotify` so File Explorer updates immediately without restarting.
- **One-Click Reset:** Restore any folder's default icon while preserving unrelated `desktop.ini` entries—or cleanly removing `desktop.ini` if no other custom settings remain.
- **Explorer Context Menu (No Admin Required):** Toggle right-click integration directly from the toolbar. Registers cleanly under `HKCU` for both folders and folder backgrounds.
- **Local Tagging & Favorites (`tags.json`):** Since most `.icl` libraries only store icons by numeric index, HighResIconPicker lets you assign comma-separated tags and star favorites. Tags are bound to each library's **SHA-256 hash**, so your labels stay intact even if you move or rename the `.icl` file.
- **Smart Search & Filtering:** Search by multi-word tags or PE resource names, jump directly to an index with `#42`, or filter down to **Favorites** and **Tagged Only**.
- **System Presets & Recent Libraries:** Quickly open built-in Windows libraries (`imageres.dll.mun`, `shell32.dll.mun`, `ddores.dll.mun`, etc.) or switch between your recently opened icon packs.
- **Native System Theme & Single-File Distribution:** Automatically follows Windows Dark/Light mode and ships as a standalone, self-contained `.exe` with no external dependencies.

## Usage

1. Download `HighResIconPicker.exe` from the [Releases](https://github.com/osmanonurkoc/HighResIconPicker/releases) page.
2. Run the executable directly—no installation required.
3. Choose a **Target Folder** (or drag and drop a folder onto the window) and open an icon library (or drop an `.icl` / `.dll` / `.exe` / `.mun` file directly into the app).
4. Double-click any icon or click **Apply Icon to Folder** to update the folder immediately.

### Tips

- **Explorer Right-Click Integration:** Check **Explorer Context Menu (HKCU)** at the top of the window to add *"Choose High-Res Icon..."* to folder right-click menus.
- **Command-Line Support:** Launch the app pre-targeted to any folder:
  ```powershell
  HighResIconPicker.exe "C:\Path\To\Your\Folder"
  ```
- **Portable Mode:** By default, `settings.json` and `tags.json` are stored in `%LocalAppData%\HighResIconPicker`. To run in portable mode, place an empty `settings.json` or `tags.json` file in the same directory as `HighResIconPicker.exe`.

## Under the Hood

HighResIconPicker avoids heavy third-party UI frameworks and relies directly on native Win32 APIs:

| Task | Win32 API |
|---|---|
| High-res icon counting & batched extraction | `PrivateExtractIconsW` / `DestroyIcon` (`user32.dll`) |
| PE string resource name enumeration | `LoadLibraryExW` / `EnumResourceNamesW` (`kernel32.dll`) |
| Folder icon assignment & reset | `SHGetSetFolderCustomSettings` (`shell32.dll`) |
| Instant File Explorer cache refresh | `SHChangeNotify` (`shell32.dll`) |

## Building from Source

### Prerequisites
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- Windows 10 or Windows 11 (x64)

### Build Commands

Run the included build script (`compile.cmd`), or publish directly via the CLI:

```powershell
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true
```

The standalone executable will be generated at:
`bin\Release\net10.0-windows\win-x64\publish\HighResIconPicker.exe`

## Author

Developed by **Osman Onur Koç** — [osmanonurkoc.com](https://osmanonurkoc.com)

## License

This project is licensed under the MIT License. See the `LICENSE` file for details.
