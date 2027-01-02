# Tasks: Editor FIT Import & Export

## 1. Core Models & Catalog Mapping
- [x] 1.1 Add `FitFieldId` (`int?`, JSON property `fitFieldId`) to `DataFieldDefinition` and optional FIT screen metadata (`FitSlotIndex`, `FitScreenType`, `FitLayoutVariant`, `IsContextualFitScreen`, `SlotRawFitFieldIds`) to `EditorScreen` in `src/EdgeProfileEditor.Core/EditorModels.cs`.
- [x] 1.2 Add `Distance Ahead` (`fitFieldId: 62`, Navigation category) and seed verified Edge 830 `fitFieldId` values (`3` Cadence, `6` Distance, `13` Heart Rate, `48` Speed, `56` Timer, `62` Distance Ahead, `79` 3s Avg Power) in `src/EdgeProfileEditor.Web/wwwroot/data/field-library.json`.
- [x] 1.3 Add a 0-field Special Screen template (or fallback handling) in `src/EdgeProfileEditor.Web/wwwroot/data/screen-templates.json` so enabled special screens with `f3 == 0` render cleanly on the bezel.

## 2. Core FIT Screen Codec & Validation
- [x] 2.1 Create `src/EdgeProfileEditor.Core/FitScreenCodec.cs` to extract `FitScreenProfile` (`ProfileName`, `ProductId`, `InferredGeneration`, `FitDocument`, `Screens`) from `global=0`, `global=12`, and `global=14` messages, ordering enabled screens (`f1 == 1`) by `f9` (contextual `f9 == 255` last) and mapping `f7[0..f3-1]` via `fitFieldId` with `SlotRawFitFieldIds` fallback.
- [x] 2.2 Implement `FitScreenCodec.ApplyAndEncode(...)` to patch `sport.name` and `global=14` screen slots (in-place edits, reordering `f9`, disabling removed slots `f1 = 0`, claiming unused slots `f1 == 255` for added screens) while preserving all disabled/unused slots and all non-screen messages, then re-encode via `FitRoundTripper.Encode` and verify `IsFit`, CRC-16 `IntegrityOk`, and `HasFileId`.
- [x] 2.3 Add FIT-export validation in `EditorValidator` (or `FitScreenCodec`) to flag any slot on an imported `.fit` profile that references a catalog field with `FitFieldId == null` so synthetic catalog IDs are never written to binary `.fit` files.

## 3. Screen Editor UI (`/editor`)
- [x] 3.1 Add **Import `.fit`** (`InputFile`, max 10 MB) and **Download Edited `.fit`** buttons plus a status/verification banner to `src/EdgeProfileEditor.Web/Components/Pages/Editor.razor`.
- [x] 3.2 Wire `.fit` import in `Editor.razor` to load `FitDocument`, profile name, inferred generation, and enabled screens (Data + Special Screens), and update **Reset** to clear any loaded `.fit` state.
- [x] 3.3 Update bezel slot rendering, drag-and-drop swap, and slot clear in `Editor.razor` to display unmapped `SlotRawFitFieldIds` as `FIT Field #<id>` (`RAW FIT` badge), preserve them on swap, and clear raw IDs when replaced by a library field.
- [x] 3.4 Wire **Download Edited `.fit`** to run `FitScreenCodec.ApplyAndEncode(...)`, stream the verified `.fit` via `edgeProfileEditor.downloadBase64File`, and surface clear warnings if any slot contains an unmapped catalog field.
- [x] 3.5 Rebuild Tailwind CSS (`npm --prefix src/EdgeProfileEditor.Web run build:css`) after Razor template changes.

## 4. Tests & Verification
- [x] 4.1 Add unit tests in `tests/EdgeProfileEditor.Core.Tests/` covering `FitScreenCodec.Extract` (ordering by `f9`, Data + Special screens, mapped + unmapped `f7` IDs, preserving disabled/unused slots, invalid input handling).
- [x] 4.2 Add unit tests in `tests/EdgeProfileEditor.Core.Tests/` covering `FitScreenCodec.ApplyAndEncode` (field edit, screen reorder, screen add/delete, CRC-16 + `file_id` verification, untouched non-screen messages, and rejecting unmapped synthetic catalog IDs).
- [x] 4.3 Run `dotnet test` and verify all existing and new tests pass.
