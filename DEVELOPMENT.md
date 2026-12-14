# Build and checks

Use Windows PowerShell or PowerShell 7 on Windows with .NET Framework 4.8. The build uses the local framework C# compiler and WPF. The application icon and preview background are generated locally. No package restore is needed.

- `.\build.ps1` builds the standalone Windows application in `dist\Deskloom.exe`.
- `.\build.ps1 -Test` runs offline tests with synthetic desktop entries and a simulated positioner. These cover classification, pins, grid fitting, negative monitor coordinates, saved settings, invalid imports, failed moves, rollback, protected and named saves, restoration across restarts, free-space placement, legacy settings, custom sets, concave lasso paths, label drags and rendering in both languages. The examples in `artifacts\*.png` contain sample icons.
- `.\build.ps1 -Probe` builds `artifacts\ShellProbe.exe`. Run it in the same user session as Explorer to check enumeration, positions and capacity without changing them.
- `.\build.ps1 -BuildSmoke` builds `artifacts\WindowSmoke.exe`. The off-screen test uses a read-only scan, an in-memory save library, and disabled Apply, Restore and Undo operations. It exercises the editor controls and checks the native overlay flags, hit testing and placement immediately above the visible desktop. The capacity assertion expects a desktop with enough room for the standard six areas.
- `.\build.ps1 -Test -Package` builds, tests and packages the executable and user guide.

## Structure

`Shell.cs` uses IShellWindows, IShellBrowser and IFolderView2 to enumerate Explorer items and request position changes. All temporary item ID lists are released at the end of the scan. `Catalog.cs` extracts the icon bitmaps, classifies them and measures the grid. `Planner.cs` fits groups to a screen's work area. `Desktop.cs` handles preflight, backup, movement, readback, rollback and undo. The IPositioner interface lets tests simulate partial failure without operating on a real user's desktop.

`Program.cs` manages startup, the single instance, tray and editor history. `Board.cs` renders the preview and the live area boundaries. `Overlay.cs` positions transparent windows without attaching to or modifying Explorer's windows.

## Version 1.1

`Saves.cs` stores independent JSON snapshots in the local Saves directory. The first save for each display configuration is protected. New entries are placed outside existing regions when possible. A save preview checks display geometry, reserves surviving entries and fills remaining slots. All desktop changes still pass through the same validation, backup and rollback path. `SavesPage.cs` provides review and manual saves.

`GroupSets.cs` handles new named sets and group creation. Existing modes keep their original keys. A named set uses a separate ID and retains the source mode when copied. `Boundaries.cs` simplifies traced paths, tests point inclusion and projects tag anchors onto the visible contour. Coordinates of the outline, tag and captured icon centers are normalized to the area. The version 2 settings reader accepts version 1 files.

## Live verification scope

The build was checked with the stock Windows 10 Explorer desktop and .NET Framework 4.8.1. The read-only scan and off-screen UI test used the interactive session. Tests for moves and undo used a simulated positioner. No repositioning call was made on the user's live desktop. Windows 11 and mixed-DPI monitor setups were not tested here.
