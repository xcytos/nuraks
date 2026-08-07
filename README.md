# NurAks

Desktop ambient lighting platform for Windows.

## Features

- **Edge Lighting**: Ambient glow around display edges
- **4 Edge Styles**: Solid, Border, Glow, Ambient
- **3 Animations**: Static, Breathing, Rainbow
- **4 Edge Selection**: Top, Bottom, Left, Right (independent)
- **Preset System**: 4 built-in + custom presets
- **Dashboard UI**: Modern WinUI 3 interface
- **Performance**: 60 FPS, <50MB RAM, <2% CPU

## Requirements

- Windows 10 (1903+) or Windows 11
- .NET 8.0 Runtime
- DirectX 11 compatible GPU

## Installation

1. Download the latest release
2. Extract to `C:\NurAks`
3. Run `NurAks.Dashboard.exe`

## Usage

1. Launch NurAks from Start Menu or system tray
2. Navigate to Edge Lighting page
3. Enable edges and configure styles
4. Save as preset for quick access

## Configuration

Configuration is stored in:
```
%AppData%\NurAks\config.json
```

Presets are stored in:
```
%AppData%\NurAks\Presets\
```

## Development

### Build from Source

```bash
dotnet restore
dotnet build
```

### Project Structure

```
NurAks.Common/        - Shared interfaces, models, enums
NurAks.Core/          - Rendering engine, overlay, config
NurAks.EdgeLighting/  - Edge lighting feature
NurAks.Dashboard/     - WinUI 3 UI
NurAks.Presets/       - Preset management
```

## License

MIT License
