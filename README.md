# Garmin Edge Profile Editor

An ASP.NET Core Blazor Web App (`.NET 10`, Tailwind CSS v4, `Garmin.FIT.Sdk`) to inspect, diff, back up, clone, visually design, and safely deploy Garmin Edge activity profiles (`GARMIN/Sports/*.fit`) across **x30**, **x40**, and **x50** generations.

> **Safety first:** Always deploy edited or cloned `.fit` files to `GARMIN/NewFiles/` — never overwrite `GARMIN/Sports/` directly.

## Features

- **Home (`/`)** — Overview of features, safety rules, and 3-step workflow.
- **Inspector & Round-Trip (`/inspector`)** — Decodes every FIT message (preserving unknown/undocumented messages and raw field numbers), exports JSON dumps, and downloads CRC-16 verified round-trip `.fit` files.
- **Diff Tool (`/diff`)** — Side-by-side comparison of `before.fit` and `after.fit` highlighting added, removed, and modified message/field IDs.
- **Device & Backups (`/device`)** — Scans mounted Garmin drives (or a local test folder), saves timestamped backups under `backups/`, clones profiles with a new name, and deploys safely to `GARMIN/NewFiles/`.
- **Visual Screen Editor (`/editor`)** — Drag-and-drop Edge bezel editor with:
  - **Generation filtering (`x30` | `x40` | `x50`)** with amber badges for generation-exclusive fields (`x40+ only`, `x50 only`)
  - **68 categorized native fields** (including `Workout` fields) with description subtitles
  - **19 templates** (1–10 field layouts, A/B variants, and special overlay screens)
  - **4 native presets**: `Race`, `Training Circuit`, `Training`, and `Training Plan` (with inline preset editing)
  - **Day / Dark** preview toggle and real-time slot compatibility warnings

See [SPEC.md](SPEC.md) for the full architecture-agnostic specification.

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
