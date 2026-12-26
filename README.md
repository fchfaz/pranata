# Pranata

Desktop fences for Windows 10/11 (C#, WPF, .NET 8).

## Build

Install the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0), then run `build.bat` (or `dotnet build App\App.csproj`).

Run tests:

```powershell
dotnet run --project Tests\Tests.csproj
```

## Usage

### Fences
- **Add items:** Drag files or folders onto a fence. Only references are stored; files are never moved.
- **Move:** Drag the title bar.
- **Roll up / down:** Double-click the title bar.
- **Resize:** Drag the bottom-right corner grip.
- **Search:** Click the search icon in the title bar. Press `Esc` to clear and close.
- **Context menu (right-click title bar):** Rename, auto-sort rules, color, per-fence appearance, sort mode, open folder (portals), refresh, duplicate, lock/unlock, roll up/down, delete.

### System Tray
Right-click the Pranata tray icon to:
- Create a new fence or folder portal
- Auto-sort desktop files into matching fences
- Open **Settings** (themes, colors, layout, typography, icons, hover fade & auto-unroll)
- Set snap-to-grid size (`Off`, `10`, `20`, `40 px`)
- Export or import `layout.json`
- Roll up / roll down all fences
- Lock all fence positions
- Arrange fences in a grid
- Toggle Windows desktop icons
- Save or restore layout snapshots
- Toggle **Start with Windows**
- Open **About** or **Exit**

Double-click the tray icon to hide or show all fences.

### Hotkeys
- `Ctrl+Alt+P` — Peek fences above other windows
- `Ctrl+Alt+H` — Hide / show fences

## Data

Layout and settings are stored at `%APPDATA%\Pranata\layout.json`.
