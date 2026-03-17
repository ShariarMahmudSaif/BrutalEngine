# ▮ BRUTAL ENGINE — Forensic Imaging Workbench

**Industrial-grade, offline-first forensic image analysis for factories, aerospace, and energy plants.**

![.NET 8](https://img.shields.io/badge/.NET-8.0-purple) ![Offline](https://img.shields.io/badge/Cloud-NONE-red) ![License](https://img.shields.io/badge/License-Free%20Use-blue)

---

## Screenshot

![BrutalEngine Screenshot](screenshot.png)

---

## Quick Start

```powershell
# Build
dotnet build BrutalEngine.sln --configuration Release

# Run
dotnet run --project src/BrutalEngine.App
```

**Requirements:** .NET 8 SDK, Windows 10/11

---

## Architecture

```
BrutalEngine.sln
├── src/BrutalEngine.Core/        # Engine library (platform-independent)
│   ├── Models/                   # ForensicImage, EditOperation, Metadata, Audit
│   ├── Pipeline/                 # ImagePipeline, GpuRenderer (SkiaSharp)
│   ├── Filters/                  # 9 industrial/forensic filters
│   ├── IO/                       # Memory-mapped 8K+ image loader
│   ├── Metadata/                 # JSON sidecars + encrypted SQLite DB
│   ├── Batch/                    # Multi-threaded batch processor
│   ├── Persistence/              # Infinite undo/redo stack
│   └── Security/                 # AES-256-GCM encryption
│
└── src/BrutalEngine.App/         # WPF desktop application
    ├── Themes/BrutalDark.xaml    # Industrial dark theme
    ├── ViewModels/               # MVVM (MainViewModel, RelayCommand)
    ├── Converters/               # WPF value converters
    ├── MainWindow.xaml           # Full workbench layout
    └── App.xaml                  # Application entry point
```

---

## Core Principles

| Principle | Implementation |
|---|---|
| **Offline-first** | Zero cloud dependencies. All AI/filters run locally. |
| **No paid APIs** | SkiaSharp, SQLite, .NET crypto — all open-source. |
| **Immutable evidence** | Raw images NEVER modified. Edits stored as JSON sidecars. |
| **Forensic integrity** | SHA-256 hashing with tamper detection on every load. |
| **Industrial UX** | Keyboard-first, high-contrast dark theme, Consolas monospace. |

---

## Phase 1 MVP Features (Shipped)

### GPU Image Pipeline
- SkiaSharp-based rendering with zoom/pan viewport
- Memory-mapped file I/O for 8K+ images (no managed heap bloat)
- Thumbnail generation with codec-level downsampling
- Pixel grid overlay at 800%+ zoom
- Crosshair + zoom badge HUD

### Industrial Filters (9)
| Filter | Hotkey | Purpose |
|---|---|---|
| Denoise | F1 | Gaussian blur noise reduction |
| Sharpen | F2 | Unsharp mask enhancement |
| Histogram EQ | F3 | Contrast normalization for low-vis images |
| Edge Detect | F4 | Sobel operator for crack/defect highlight |
| Grayscale | F6 | Standard inspection view |
| Thermal Map | F7 | False-color thermal palette mapping |
| Rust Overlay | F8 | HSV-based corrosion isolation |
| Brightness/Contrast | — | Matrix-based adjustment |
| Invert | — | Color inversion for overlay analysis |

### Metadata Persistence
- **JSON sidecars** (`.brutal.json`) — non-destructive edit chains
- **Encrypted SQLite** — image catalog, audit trail, operators
- Atomic writes (temp + rename) for crash safety
- Hash verification on sidecar restore (tamper detection)

### Forensic Compliance
- SHA-256 hash computed at import, verified on demand (F5)
- Operator audit trail (every action logged with timestamp)
- Role-based access model (Admin/Engineer/Auditor)
- AES-256-GCM encryption for secure evidence packaging

### Batch Processing
- Multi-threaded pipeline (`Parallel.ForEachAsync`)
- Progress reporting per-image
- Configurable output format (PNG/JPEG/WebP)
- Auto-creates timestamped output directories

### Infinite Undo/Redo
- Bitmap snapshot stack (configurable depth, default 200)
- Ctrl+Z / Ctrl+Y with full state restore

---

## Keyboard Shortcuts

| Key | Action |
|---|---|
| `Ctrl+O` | Open / import image |
| `Ctrl+S` | Save sidecar |
| `Ctrl+E` | Export processed image |
| `Ctrl+Z` | Undo |
| `Ctrl+Y` | Redo |
| `Ctrl++` | Zoom in |
| `Ctrl+-` | Zoom out |
| `Ctrl+0` | Zoom to fit |
| `Ctrl+1` | Zoom 100% |
| `F1`–`F8` | Quick-apply filters |
| `F5` | Verify SHA-256 integrity |
| `Mouse wheel` | Zoom |
| `Middle drag` / `Space+drag` | Pan |

---

## Roadmap

- [x] **Phase 1**: GPU pipeline, metadata persistence, industrial filters ✅
- [ ] **Phase 2**: ONNX SAM smart-object cutting, ghost overlay, OpenCV stitching
- [ ] **Phase 3**: Batch propagation engine, collage builder, PDF/Word report export
- [ ] **Phase 4**: Predictive wear CNN, IoT sensor sync, blockchain ledger
- [ ] **Phase 5**: AR headset export, federated learning, LAN cross-factory sync

---

## Tech Stack

| Layer | Technology |
|---|---|
| UI Framework | WPF (.NET 8) |
| Graphics | SkiaSharp 2.88 |
| Image I/O | Memory-mapped files + SkiaSharp codecs |
| Database | SQLite (Microsoft.Data.Sqlite) |
| Encryption | AES-256-GCM (.NET crypto) |
| Filters | SkiaSharp image filters + pixel shaders |

**Zero cloud. Zero subscriptions. Zero compromises.**
