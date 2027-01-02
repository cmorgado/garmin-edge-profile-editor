# Design: Device-Accurate Garmin Edge Screen Layouts

## Context
`garmindevices/` in the repository contains official Garmin Connect IQ SDK descriptors (`compiler.json` and `simulator.json`) for 18 Edge devices spanning 6 distinct layout families:
- **Standard x30 / 540 / 840 (15 layouts):** `edge530`, `edge830`, `edge1030`, `edge1030plus`, `edge1030bontrager`, `edge540`, `edge840`, `edge520plus`
- **Large x40 (24 layouts):** `edge1040`
- **Large x50 / x60 (24 layouts):** `edge1050`, `edge1060`
- **Mid x50 (23 layouts):** `edge550`, `edge850`
- **Compact 130 (12 layouts):** `edge130`, `edge130plus`
- **Legacy (10 layouts):** `edge_520`, `edge820`, `edge_1000`

Each `simulator.json` defines `layouts[].datafields.datafields[]`, where each layout has a `name` (e.g., `"6 Fields B"`) and `fields[]` containing exact pixel `location` (`x, y, width, height`) and `data.font` (`numberMedium`, `numberHot`, `numberThaiHot`).

## Goals / Non-Goals

**Goals:**
- Generate a compact, deterministic `wwwroot/data/device-layouts.json` from `garmindevices/` via a standalone Python script (`scripts/generate-device-layouts.py`) while keeping `garmindevices/` in the repository as the authoritative source.
- Support proportional row heights (`gridRows`) and optional row spans (`gridRow`) in `EditorModels.cs` and `Editor.razor` so both the Edge bezel and miniature template thumbnails match real device geometry.
- Replace the 3-way generation-only selector in `/editor` with a grouped 18-device selector (defaulting to `edge830`) that automatically drives field-library generation filtering (`x30`/`x40`/`x50`), bezel title, aspect ratio, and available layout templates.
- Keep `screen-presets.json`, existing unit tests, and `.fit` import/export working seamlessly across device switches.

**Non-Goals:**
- Removing `garmindevices/` from the repository (explicitly kept as source of truth).
- Bundling `garmindevices/` into the published Docker runtime image (only the generated `wwwroot/data/device-layouts.json` is shipped in `EdgeProfileEditor.Web`).
- Using `device.png` bitmap bezels (we keep our crisp Telemetry Slate CSS bezel, dynamically adjusting its label and LCD aspect ratio to the selected device).

## Decisions

### 1. Deterministic Layout Generator (`scripts/generate-device-layouts.py`)
For each device directory in `garmindevices/*/`:
1. Read `compiler.json` (`displayName`, `deviceId`) and `simulator.json` (`display.location.width`, `display.location.height`, `display.isTouch`, and the first non-empty `layouts[].datafields.datafields[]`).
2. Group each layout's `fields[]` by `y` (sorted ascending) and within each row by `x` (sorted ascending) to obtain deterministic slot order `0..N-1`:
   - `gridColumns`: `"1fr"` if every row has 1 column, otherwise `"1fr 1fr"`.
   - `gridRows`: compute simplified integer `fr` weights from each row's pixel height relative to the minimum row height (e.g., `63, 126, 62, 63` -> `"1fr 2fr 1fr 1fr"`; for variable-ratio layouts like `edge850` `5 Fields A` (`60, 208, 110, 118`), emit exact pixel-proportional `fr` weights like `"60fr 208fr 110fr 118fr"` when ratios aren't clean small integers).
   - For each slot:
     - `size`: `"full"` if `field.location.width >= 0.75 * displayWidth`, else `"half"`.
     - `gridColumn`: `"1 / span 2"` when `gridColumns == "1fr 1fr"` and the row has 1 column; omitted otherwise.
     - `isHero`: `true` if `rowWeight >= 1.75` (tall 2× row) or `data.font` is `numberHot`/`numberThaiHot` in a full-width slot, so the bezel renders larger hero telemetry typography.
   - `fitFieldCount`: actual number of slots (`len(fields)`).
   - `fitLayoutCode`: 0-based variant index within each `fitFieldCount` (`0` = A, `1` = B, `2` = C, `3` = D).
   - `templateId`: deterministic slug from the layout name (e.g., `1-field`, `2-field`, `3-field-a`, `3-field-b`, `6-field-a`, `6-field-b`, `7-field-a`, `7-field-b`, `8-field`, `9-field`, `10-field`).
3. Attach generation (`x30` for Legacy/x30 devices, `x40` for 540/840/1040, `x50` for 550/850/1050/1060), UI group label (`Edge x30`, `Edge x40`, `Edge x50 / x60`, `Legacy & Compact`), and known Garmin FIT `file_id.product` IDs (e.g. `edge830` -> `[3122]`, `edge530` -> `[3121]`, `edge1030` -> `[2713]`, `edge1030plus` -> `[3570]`, `edge1040` -> `[3843]`, `edge540` -> `[4061]`, `edge840` -> `[4062]`, `edge1050` -> `[4440]`).
4. Write compact formatted JSON to `src/EdgeProfileEditor.Web/wwwroot/data/device-layouts.json`.

### 2. Core Models (`EditorModels.cs`) & `CatalogService`
- Extend `ScreenSlotTemplate` with:
  - `string? GridRow` (`gridRow`)
  - `bool IsHero` (`isHero`)
- Extend `ScreenTemplateDefinition` with:
  - `string? GridRows` (`gridRows`)
- Add `DeviceProfileDefinition`:
  - `DeviceId`, `DisplayName`, `Generation` (`x30`/`x40`/`x50`), `Group`, `ScreenWidth`, `ScreenHeight`, `IsTouch`, `FitProductIds`, `Templates` (`List<ScreenTemplateDefinition>`).
- In `CatalogService`:
  - Load `device-layouts.json` alongside `field-library.json`, `screen-templates.json` (which still supplies the shared `special` screens: Map, Elevation, ClimbPro, Lap Summary, Virtual Partner, Special Screen), and `screen-presets.json`.
  - Expose `Devices`, `DevicesById`, and `GetTemplatesForDevice(string deviceId)` (returning that device's official data templates + the shared special screen templates).

### 3. Screen Editor UI (`/editor`) & Preset/Device Switching
- Replace the 3-button generation toggle with a grouped `<select>` device picker (`Edge x30`, `Edge x40`, `Edge x50 / x60`, `Legacy & Compact`) defaulting to `edge830`, paired with a small generation pill (`x30` / `x40` / `x50`) so the active field-filtering generation is always visible at a glance.
- When switching devices:
  - Update `_selectedDeviceId` and derive `_selectedGeneration = device.Generation`.
  - For each active `EditorScreen`, if its `TemplateId` isn't in the newly selected device's template set, map it gracefully by `(fitFieldCount, fitLayoutCode)` (or nearest `fitFieldCount`) so no slot assignments are lost.
- When rendering the bezel LCD and miniature template thumbnails:
  - Apply `grid-template-rows: @tpl.GridRows;` when `GridRows` is non-empty, and `grid-row: @slot.GridRow;` when `GridRow` is non-empty.
  - Dynamically size the LCD height/aspect ratio subtly to reflect compact (`246x322`) vs tall (`282x470` / `480x800`) devices.
  - Render `IsHero` slots with larger bold telemetry numbers (`text-3xl`).
- Update `screen-presets.json` template IDs (`7-field` -> `7-field-a`) and add a fallback in `AddPresetScreen` (match by `templateId`, else match by field count `7` + layout code) so presets work on every device (including `edge850` which has a single `7-field`, or `edge130` which caps at 8 fields).

### 4. FIT Device Inference (`FitScreenCodec.cs`)
- Add `InferredDeviceId` (`string?`) to `FitScreenProfile` and a `InferDeviceId(ushort? productId)` lookup matching the known Garmin Edge product IDs.
- In `Editor.razor`'s `HandleFitUpload`, first inspect `file_id.product` (via `FitScreenCodec.InferDeviceId`) to pick the device's official templates BEFORE calling `FitScreenCodec.Extract(...)` so imported `global=14` screens immediately bind to the exact device's layouts!

## Risks / Trade-offs
- **Garmin SDK quirk on `edge1040` `6 Fields C`:** In Garmin's `edge1040/simulator.json`, the layout named `"6 Fields C"` actually defines 7 field rectangles (`2c | 1c(2x) | 2c | 2c`). The generator will key `fitFieldCount` off `len(fields)` (7) or deduplicate identical geometry so `FitScreenCodec` never mismatches field count against slot count.
- **Legacy devices with fewer max fields (e.g., `edge130` max 8):** Switching from a 10-field screen to `edge130` will fall back to the largest available template (8 fields) while preserving `SlotFieldIds` in memory so switching back restores them.
