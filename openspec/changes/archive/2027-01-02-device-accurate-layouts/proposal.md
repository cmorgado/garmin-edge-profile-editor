# Proposal: Device-Accurate Garmin Edge Screen Layouts

## Why
The current hand-authored `screen-templates.json` approximates Garmin Edge screen grids and does not match the actual firmware layouts (for example, `6-field-a` was modeled as a 3×2 grid instead of Edge x30's 5-row layout with 4 full-width rows + 1 split row, and `6-field-b` lacked the 2×-height hero second row). Furthermore, layout sets differ by specific Edge device model even within the same generation (e.g., Edge 840 has 15 layouts while Edge 1040 has 24; Edge 850 has 23 layouts while Edge 1050 has 24).

The repository now includes official Garmin Connect IQ device descriptors under `garmindevices/` for 18 Edge models (`edge530`, `edge830`, `edge1030`, `edge1030plus`, `edge1030bontrager`, `edge540`, `edge840`, `edge1040`, `edge550`, `edge850`, `edge1050`, `edge1060`, `edge130`, `edge130plus`, `edge_520`, `edge520plus`, `edge820`, `edge_1000`), providing exact pixel rectangles and font/height ratios for every native data screen layout.

## What Changes
- **Generator script + device-accurate layout catalog:** Add a repeatable script (`scripts/generate-device-layouts.py`) that reads `garmindevices/*/compiler.json` and `simulator.json` and generates `src/EdgeProfileEditor.Web/wwwroot/data/device-layouts.json` containing all 18 Garmin Edge devices, their screen dimensions, generation mapping, FIT product IDs, and exact data-screen templates (`gridColumns`, `gridRows`, `gridColumn`, `gridRow`, `size`, `fitFieldCount`, `fitLayoutCode`, and tall/hero slot flags).
- **Variable row height & device models in Core:** Extend `ScreenTemplateDefinition` with `GridRows`, `ScreenSlotTemplate` with `GridRow` and `IsHero`, and add `DeviceProfileDefinition` in `EdgeProfileEditor.Core/EditorModels.cs`.
- **Device model selector in `/editor`:** Replace the coarse generation-only toggle with a grouped **Garmin Edge Device selector** (preserving automatic generation mapping to `x30` / `x40` / `x50` for field-library filtering and validation), dynamically updating the bezel label, screen aspect ratio, and available layout templates (including proportional row heights on both the bezel and miniature template thumbnails).
- **Exact device detection on `.fit` import:** Extend `FitScreenCodec` to infer the exact `DeviceId` (as well as generation) from `file_id.product` (e.g., `3122` -> `edge830`) and resolve imported `global=14` screens (`f3`, `f8`) against that device's exact template catalog.

## Capabilities

### New Capabilities
*(None — extends existing `screen-editor` and `fit-engine` capabilities.)*

### Modified Capabilities
- `screen-editor`: Support device-specific official Garmin layouts with proportional row heights (`gridRows`/`gridRow`), a grouped 18-device selector, accurate bezel aspect ratios, and graceful template mapping when switching devices or applying presets.
- `fit-engine`: Infer exact `DeviceId` alongside generation from `file_id.product` so `.fit` screen import/export resolves `f3` + `f8` against the real device's layout set.

## FIT Safety & Edge Generation Impact
- **FIT Safety (`GARMIN/NewFiles/`, backups, CRC-16):**
  - No changes to `GARMIN/NewFiles/` enforcement, backup snapshot rules, or CRC-16 verification.
  - Improves FIT safety indirectly: accurate `size` (`full` vs `half`) on every slot (e.g., slots 0–3 on `6-field-a` are genuinely `full`-width) makes graph/full-width validation match what the real Edge firmware accepts, and accurate `fitLayoutCode` (`f8`) ensures exported screens use the intended layout variant.
- **Edge Generation Compatibility (`x30`, `x40`, `x50`):**
  - Supports all 18 devices in `garmindevices/`, grouped into Legacy (`x20`/`130`), `x30` (`530`/`830`/`1030`/`1030 Plus`/`1030 Bontrager`), `x40` (`540`/`840`/`1040`), and `x50` (`550`/`850`/`1050`/`1060`).
  - Field-library generation filtering continues to map legacy/x30 devices -> `x30`, x40 devices -> `x40`, and x50/x60 devices -> `x50`.
