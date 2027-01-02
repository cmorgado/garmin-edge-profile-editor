# Garmin Edge Profile Editor

![Garmin Edge Profile Editor Hero](src/EdgeProfileEditor.Web/wwwroot/images/hero-edge-telemetry.png)

Inspect, design, and safely deploy **Garmin Edge** activity profiles (`GARMIN/Sports/*.fit`) across **x30**, **x40**, and **x50** generations. Built with ASP.NET Core Blazor (`.NET 10`), **Tailwind CSS v4**, and **`Garmin.FIT.Sdk`**.

## Highlights

| Highlight | What it means |
| --- | --- |
| **NewFiles/ Only** | Always deploys to `GARMIN/NewFiles/`. Direct writes to `GARMIN/Sports/` are blocked. |
| **Auto-Backups** | Timestamped snapshots saved under `backups/` before modifying mounted drive profiles. |
| **CRC-16 Verified** | Checks `file_id`, header size, and trailing CRC-16 checksum on every write and disk re-read. |
| **Native Fields Only** | Zero Connect IQ dependency — works universally on Edge **x30**, **x40**, and **x50**. |

## Visual Screen Editor

![Visual Screen Editor Preview](src/EdgeProfileEditor.Web/wwwroot/images/feature-editor-preview.png)

Drag any of the **68 categorized native data fields** into **19 Edge screen templates** (1–10 fields, Layout A/B variants, and special Map / Elevation / ClimbPro / Lap Summary overlay screens).

- **Generation filtering (`x30` | `x40` | `x50`):** Automatically filters compatible fields and highlights generation-exclusive metrics with amber badges (`x40+ only` for *Real-Time Stamina*, *Power Guide Target*, and *ClimbPro Free Grade*; `x50 only` for *Road Hazard Alert* and *GroupRide Status*).
- **Workout fields:** Dedicated `Workout` category (*Workout Step*, *Step Target*, *Step Time Left*, *Step Dist Left*, *Next Step*, *Next Step Time*, *Workout Gauge*).
- **4 Preconfigured Presets** (with inline editing of name, description, template, and slot fields):
  - **Race** (`7-field`): `3s Avg Power` (hero), `Lap Time`, `Last Lap Time`, `Heart Rate`, `Speed`, `Cadence`, `Timer`
  - **Training Circuit** (`7-field-b`): `3s Avg Power`, `Normalized Power (NP)`, `Lap Time`, `Heart Rate`, `Speed`, `Cadence`, `Timer`
  - **Training** (`7-field-b`, no lap items): `3s Avg Power`, `Normalized Power (NP)`, `Heart Rate`, `Distance`, `Speed`, `Cadence`, `Timer`
  - **Training Plan** (`7-field`, `Workout` badge): `3s Avg Power` (hero), `Step Time Left`, `Step Target`, `Next Step`, `Heart Rate`, `Speed`, `Cadence`
- **Drag-and-drop editing:** Drop fields from the library into slots, drag between slots to swap positions, clear with `✕`, toggle **Day / Dark** preview, and get real-time warnings if a graph/full-width field lands in a half-width slot or a field isn't supported on the selected generation.

## Everything Included

- **Home (`/`)** — Feature overview, safety highlights, editor spotlight, and 3-step workflow.
- **Inspector & Round-Trip (`/inspector`)** — Decode every FIT message (preserving undocumented manufacturer-specific messages and raw field numbers), search across values, toggle unknown messages only, export JSON dumps, and download CRC-16 verified round-trip `.fit` files.
- **Diff Tool (`/diff`)** — Compare `before.fit` and `after.fit` side by side to pinpoint exact added, removed, or modified message and field IDs.
- **Device, Backups & Clone (`/device`)** — Auto-detect mounted Garmin drives (or open a local test folder), take one-click timestamped backups, clone profiles with a new name, and deploy validated files straight into `GARMIN/NewFiles/`.
- **Visual Screen Editor (`/editor`)** — Drag-and-drop Edge bezel editor with generation filtering, field description subtitles, editable presets, and layout JSON export.

## Safe 3-Step Workflow

1. **Scan & Back Up** — Connect your Edge via USB or upload a profile from `GARMIN/Sports/` and snapshot the original.
2. **Inspect, Clone & Design** — Inspect raw messages, clone with a new name, or lay out screens with drag-and-drop and verify changes with the Diff Tool.
3. **Deploy to `NewFiles/`** — Save CRC-16 verified output into `GARMIN/NewFiles/`. Reboot the Edge to import cleanly.

See [SPEC.md](SPEC.md) for the full architecture-agnostic specification (suitable for rebuilding as a Web, Android, or Desktop app).

## Solution Layout

```text
├── src/
│   ├── EdgeProfileEditor.Core/      # FIT engine, diff, backup, clone, safe deploy, editor models
│   └── EdgeProfileEditor.Web/       # Blazor Web App (Tailwind CSS v4, Telemetry Slate theme)
│       └── wwwroot/
│           ├── data/                # field-library.json, screen-templates.json, screen-presets.json
│           └── images/              # Home page illustrations
├── tests/
│   └── EdgeProfileEditor.Core.Tests/# xUnit tests (14 passing)
└── SPEC.md                          # Architecture-agnostic specification
```

## Getting Started

```bash
# Optional: rebuild Tailwind CSS after editing Razor styles
npm --prefix src/EdgeProfileEditor.Web install
npm --prefix src/EdgeProfileEditor.Web run build:css

# Run the app
dotnet run --project src/EdgeProfileEditor.Web

# Run tests
dotnet test tests/EdgeProfileEditor.Core.Tests
```

## Docker & Auto-Publish (GHCR)

Every push to `main` triggers [`.github/workflows/docker-publish.yml`](.github/workflows/docker-publish.yml) to build a multi-architecture (**`linux/amd64` + `linux/arm64`**) Docker image (Tailwind CSS v4 + .NET 10) and publish it to **GitHub Container Registry** — compatible with x86_64 hosts, **64-bit Raspberry Pi** (Pi 3/4/5), and **macOS M-series** Macs:

- `ghcr.io/cmorgado/garmin-edge-profile-editor:latest`
- `ghcr.io/cmorgado/garmin-edge-profile-editor:sha-<commit>`

> **Note:** After the first workflow run, verify the package visibility is set to **Public** under GitHub **Packages → Package settings** so it can be pulled without authentication.

### Run with Docker Compose

```bash
docker compose up -d
```

The app will be available at **http://localhost:8080** with backups persisted to `./backups`.

### Run directly with Docker

```bash
docker run -d \
  --name edge-profile-editor \
  -p 8080:8080 \
  -v "$(pwd)/backups:/app/backups" \
  ghcr.io/cmorgado/garmin-edge-profile-editor:latest
```

### Build locally

```bash
# Single-arch for the current machine (e.g., arm64 on M-series Mac / Raspberry Pi 64-bit)
docker build -t edge-profile-editor:local .

# Multi-arch build (linux/amd64 + linux/arm64)
docker buildx build --platform linux/amd64,linux/arm64 -t edge-profile-editor:local .
```
