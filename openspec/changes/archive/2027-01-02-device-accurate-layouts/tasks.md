# Tasks: Device-Accurate Garmin Edge Screen Layouts

## 1. Layout Generator & Device Catalog Data
- [x] 1.1 Create `scripts/generate-device-layouts.py` to parse `garmindevices/*/compiler.json` and `simulator.json` for all 18 Edge devices and emit `src/EdgeProfileEditor.Web/wwwroot/data/device-layouts.json` with exact `gridColumns`, `gridRows`, `gridColumn`, `size`, `isHero`, `fitFieldCount`, `fitLayoutCode`, `screenWidth`, `screenHeight`, `generation`, `group`, and `fitProductIds`.
- [x] 1.2 Run `scripts/generate-device-layouts.py` to generate `src/EdgeProfileEditor.Web/wwwroot/data/device-layouts.json` and verify Edge 830's 15 layouts (including `6-field-a` = 5 rows `[1,1,1,1,2]` and `6-field-b` = 4 rows `[2,1(2x),1,2]`), Edge 1040/1050's 24 layouts, and Edge 850's 23 layouts.
- [x] 1.3 Update `src/EdgeProfileEditor.Web/wwwroot/data/screen-presets.json` template references (`7-field` -> `7-field-a`) so presets align with official layout IDs.

## 2. Core Models, CatalogService & FIT Device Inference
- [x] 2.1 Extend `ScreenSlotTemplate` (`GridRow`, `IsHero`), `ScreenTemplateDefinition` (`GridRows`), and add `DeviceProfileDefinition` in `src/EdgeProfileEditor.Core/EditorModels.cs`.
- [x] 2.2 Update `src/EdgeProfileEditor.Web/Services/CatalogService.cs` to load `device-layouts.json` and expose `Devices`, `DevicesById`, and `GetTemplatesForDevice(string deviceId)` (combining device data templates with shared special templates).
- [x] 2.3 Extend `FitScreenCodec` (`src/EdgeProfileEditor.Core/FitScreenCodec.cs`) with `InferredDeviceId` on `FitScreenProfile` and `InferDeviceId(ushort? productId)` so `.fit` import resolves the exact device model and uses that device's official templates.

## 3. Screen Editor UI (`/editor`) & Proportional Grid Rendering
- [x] 3.1 Replace the 3-way generation toggle in `src/EdgeProfileEditor.Web/Components/Pages/Editor.razor` with a grouped Garmin Edge device `<select>` (defaulting to `edge830`) + generation badge, updating `_selectedGeneration`, bezel label, LCD aspect ratio, and available templates on device change with graceful template fallback.
- [x] 3.2 Update both the active bezel CSS Grid and the right-panel miniature template thumbnails in `src/EdgeProfileEditor.Web/Components/Pages/Editor.razor` to apply `grid-template-rows: @tpl.GridRows` and `grid-row: @slot.GridRow`, and render `IsHero` slots with larger hero telemetry typography.
- [x] 3.3 Update `HandleFitUpload` and `AddPresetScreen` in `src/EdgeProfileEditor.Web/Components/Pages/Editor.razor` to auto-select `InferredDeviceId`, resolve FIT screens against the detected device's templates, and fall back cleanly for presets across devices.
- [x] 3.4 Rebuild Tailwind CSS (`npm --prefix src/EdgeProfileEditor.Web run build:css`) after Razor template changes.

## 4. Tests & Verification
- [x] 4.1 Add unit tests in `tests/EdgeProfileEditor.Core.Tests/` verifying `device-layouts.json` geometry (Edge 830 `6-field-a` = 5 rows with slots 0–3 full and 4–5 half; `6-field-b` = 4 rows with 2x-height row 2; all 18 devices present) and `EditorValidator` graph-field validation on full vs half slots.
- [x] 4.2 Add unit tests in `tests/EdgeProfileEditor.Core.Tests/FitScreenCodecTests.cs` verifying `InferDeviceId` (`3122` -> `edge830`, `3843` -> `edge1040`, `4440` -> `edge1050`) and Edge 830 `6-field-a` resolution on `.fit` extraction.
- [x] 4.3 Run `dotnet test` and `dotnet build` on `EdgeProfileEditor.Web` and verify all tests and builds pass with 0 errors.
