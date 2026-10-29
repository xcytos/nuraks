# Development Phases: Desktop Wallpaper Mode + Pattern Gallery Fix

**Session:** PS004  
**Checkpoints:** PS004-CP005, PS004-CP006, PS004-CP007  
**Build Status:** 0 errors (pre-existing CS1998 warning only)  
**Tests:** 66 pass (33 Common + 9 Presets + 24 Wallpaper)

## Phase 1: DesktopWallpaperService (COM IDesktopWallpaper wrapper)

### Created
- `src/NurAks.Wallpaper/DesktopWallpaperService.cs`

### Modified
- `src/NurAks.Common/Models/WallpaperConfig.cs` — Added `WallpaperRenderMode` enum + `RenderMode` property

### Details
- `IDesktopWallpaper` COM interface (GUID: `C2B9FE8B-2D37-4366-AB6D-D03030CB1049`)
- CLSID: `05258314-D68F-4573-AEAB-702E19F90433`
- Methods: `SetWallpaper()`, `GetWallpaper()`, `GetMonitorDevicePathAt()`, `GetMonitorDevicePathCount()`
- Save/restore original wallpaper per-monitor
- BMP file export (14-byte header + 40-byte DIB header + BGRA8 pixel data, top-down via negative height)
- Temp path: `%TEMP%/NurAksWallpaper.bmp`

## Phase 2: WallpaperEngine Desktop Mode

### Modified
- `src/NurAks.Wallpaper/WallpaperEngine.cs`

### Details
- Added fields: `_desktopWallpaper`, `_desktopTarget`, `_frameCounter`, `DesktopFrameSkip=12`
- `RenderFrame()` branches on `RenderMode`: Overlay vs Desktop
- `RenderFrameDesktop()`: renders to offscreen `CanvasRenderTarget`, saves BMP, sets wallpaper
- `EnsureDesktopWallpaper()` / `EnsureDesktopTarget()` lazy init helpers
- `Start()`/`Stop()` conditionally show overlay or init/restore desktop wallpaper
- `Dispose()` cleans up COM object and render target
- Desktop updates at ~5 FPS (every 12th frame at 60fps) since hex ring geometry is static, only RGB colors animate

## Phase 3: Pattern Gallery Fix

### Created
- `src/NurAks.Dashboard/Controls/WrapPanel.cs` — Custom Panel subclass (WinUI 3 has no built-in WrapPanel)

### Modified
- `src/NurAks.Dashboard/Pages/WallpaperPage.xaml` — Replaced `<StackPanel x:Name="PatternGallery">` with `<local:WrapPanel x:Name="PatternGallery" Spacing="12" />`

### Details
- WrapPanel supports `Spacing` property between items
- Items flow left-to-right, wrapping to next row
- Card width: 140px, Spacing: 12px → ~7-8 cards per row on 1080p screen

## Phase 4: UI Mode Toggle + ViewModel Integration

### Modified
- `src/NurAks.Dashboard/Pages/WallpaperPage.xaml` — Added `RenderModeCombo` ComboBox (Overlay / Desktop)
- `src/NurAks.Dashboard/Pages/WallpaperPage.xaml.cs` — Added `RenderModeCombo_SelectionChanged` handler
- `src/NurAks.Dashboard/ViewModels/WallpaperViewModel.cs` — Added `RenderMode` property, wired into `ApplyWallpaperConfig()`

### Details
- ComboBox options: "Overlay Window" (Tag=Overlay), "Desktop Wallpaper" (Tag=Desktop)
- Mode change triggers `ApplyWallpaperConfigCommand`
- When Desktop mode selected, `WallpaperEngine.Start()` initializes `IDesktopWallpaper` instead of showing overlay
- When overlay window exists and mode switches, `WallpaperEngine.Stop()` restores original wallpaper

## Phase 4: Desktop Wallpaper Mode Validation + Tests
- Created `tests/NurAks.Wallpaper.Tests/NurAks.Wallpaper.Tests.csproj` (x64, WindowsAppSdkSelfContained)
- Created `tests/NurAks.Wallpaper.Tests/Models/WallpaperConfigTests.cs` (5 tests)
- Created `tests/NurAks.Wallpaper.Tests/Utils/BmpExporterTests.cs` (9 tests)
- Created `tests/NurAks.Wallpaper.Tests/WallpaperEngineTests.cs` (6 tests)
- Total: **24 new tests, all passing**

## Phase 5: Multi-Monitor Resolution + Shader Color Cycling
- Added `GetDesktopMonitors()` to `DesktopWallpaperService` — uses `MonitorManager` to enumerate monitors, cross-references device paths with monitor dimensions
- Added `SetWallpaperForMonitor(monitorID, pixels, width, height)` — per-monitor BMP creation + wallpaper setting
- Added `DesktopMonitor` class (DTO: MonitorID, Width, Height, IsPrimary)
- Updated `WallpaperEngine.RenderFrameDesktop()`:
  - When `MultiMonitorIndependent=true`: renders each monitor at its native resolution, sets per-monitor wallpaper
  - When false: single render at primary monitor resolution, sets for all monitors
- Updated `EnsureDesktopTarget(width, height)` to accept dimensions
- Black background in desktop mode (wallpapers can't be transparent)
- Shader color cycling already wired: `HexRingPattern.BuildContext()` computes `RgbPhase = time * config.RgbPhaseSpeed`, passed to shader via `WallpaperRenderer.ApplyUniforms()`

## Phase 6: Performance Optimizations (async/await + shader pre-load + preview FPS)

### Modified
- `src/NurAks.Wallpaper/WallpaperEngine.cs`
- `src/NurAks.Wallpaper/WallpaperRenderer.cs`
- `src/NurAks.Wallpaper/WallpaperController.cs`
- `src/NurAks.Dashboard/Pages/WallpaperPage.xaml.cs`

### Details
- **Pre-initialize DesktopWallpaperService** in `InitializeAsync()` instead of `Start()` — eliminates `GetAwaiter().GetResult()` blocking on render thread
- **Shader pre-loading** — `WallpaperRenderer.PreloadShaders()` called during `InitializeAsync()` to load all pattern shaders into cache before first render
- **Cache `_desktopMonitors`** list instead of calling `GetDesktopMonitors()` every frame (was calling `MonitorManager.Refresh()` on every render)
- **Reduced preview FPS** from 30 to 15 — 600x340px preview doesn't need 30 FPS, halves GPU readback cost
- **Skip-when-unchanged** preview — added `_previewDirty` flag + `_lastPreviewedPatternId` to avoid redundant renders
- **Removed `FlushAsync()`** from preview stream — `InMemoryRandomAccessStream` is in-memory, no flush needed
- **Added `HorizontalAlignment.Left`** to pattern cards — ensures `WrapPanel` lays out cards side-by-side rather than stretching full-width

## Build Results
- 0 errors (pre-existing CS1998 warning in RgbSyncService.cs:151)
- **66 tests pass total**: 33 Common + 9 Presets + 24 Wallpaper
- Files changed: 15 (4 created, 6 modified source; 5 test files created, 1 csproj modified)

## Files Changed Summary
| File | Action | Phase |
|------|--------|-------|
| `src/NurAks.Wallpaper/DesktopWallpaperService.cs` | Modified | 1, 5 |
| `src/NurAks.Wallpaper/Utils/BmpExporter.cs` | Created | 1 |
| `src/NurAks.Common/Models/WallpaperConfig.cs` | Modified | 1 |
| `src/NurAks.Wallpaper/WallpaperEngine.cs` | Modified | 2, 5 |
| `src/NurAks.Dashboard/Controls/WrapPanel.cs` | Created | 3 |
| `src/NurAks.Dashboard/Pages/WallpaperPage.xaml` | Modified | 3, 4 |
| `src/NurAks.Dashboard/Pages/WallpaperPage.xaml.cs` | Modified | 4 |
| `src/NurAks.Dashboard/ViewModels/WallpaperViewModel.cs` | Modified | 4 |
| `tests/NurAks.Wallpaper.Tests/NurAks.Wallpaper.Tests.csproj` | Created | 4 |
| `tests/NurAks.Wallpaper.Tests/Models/WallpaperConfigTests.cs` | Created | 4 |
| `tests/NurAks.Wallpaper.Tests/Utils/BmpExporterTests.cs` | Created | 4 |
| `tests/NurAks.Wallpaper.Tests/WallpaperEngineTests.cs` | Created | 4 |
