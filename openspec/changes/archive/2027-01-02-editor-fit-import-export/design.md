# Design: Editor FIT Import & Export

## Context
Garmin Edge activity profiles (`GARMIN/Sports/*.fit`) encode screen configurations in undocumented `global=14` messages alongside ~100 other profile messages (`file_id`, `sport`, zones, alerts, map settings, power curves). Analysis of a real Edge 830 (`product=3122`) profile (`CyclingCyclocrossCICLOCROSS.fit`, 121 messages) confirmed the exact binary layout of `global=14`:

- `f254` (`uint16`): Fixed slot index (`0..30`).
- `f1` (`enum`): Enabled state (`1` = enabled, `0` = disabled, `255` = unused slot).
- `f3` (`uint8`): Active data field count (`0..10`).
- `f4` (`uint8[10]`): Slot indices `[1..10]`.
- `f6` (`string`): Optional custom screen name.
- `f7` (`uint16[10]`): Garmin native data field IDs (first `f3` entries are active; trailing entries may hold stale IDs or `65535`).
- `f8` (`enum`): Layout variant code.
- `f9` (`uint8`): Display order (`0..N` for ordered screens; `255` for contextual/disabled screens).
- `f10` (`enum`): Screen type (`0`, `1`, ... for custom Data Screens; non-data values such as `25`, `32`, `38`, `44`, `57`, `74`, `104` for built-in Special Screens).

Meanwhile, the Visual Screen Editor (`/editor`) currently holds synthetic catalog IDs (`1001`, `2001`, ...) in `field-library.json` and only exports Layout JSON.

## Goals / Non-Goals

**Goals:**
- Self-contained `.fit` import and `.fit` export directly inside `/editor`.
- Non-destructive round-trip editing: preserve every non-screen message, every disabled (`f1=0`) and unused (`f1=255`) screen slot, and every unmapped Garmin FIT field ID.
- Show all enabled screens (Data Screens and Special Screens with their overlay slots) in display order (`f9`).
- Prevent writing synthetic catalog IDs (`1001`, `2001`, ...) into binary `.fit` files.

**Non-Goals:**
- Cross-page shared profile session between `/inspector`, `/device`, and `/editor` (explicitly scoped to `/editor` only).
- Direct writing to `GARMIN/Sports/` or automated USB deployment from `/editor` (exported `.fit` is downloaded for manual placement in `GARMIN/NewFiles/`).
- Complete reverse-engineering of every single Garmin x30/x40/x50 field ID and special page code upfront (unknown IDs are handled gracefully and can be incrementally added to `field-library.json`).

## Decisions

### 1. New Core Module: `FitScreenCodec` (`EdgeProfileEditor.Core`)
Add a dedicated, UI-agnostic service `FitScreenCodec` with two main operations:
- `FitScreenProfile Extract(byte[] sourceBytes, IReadOnlyList<DataFieldDefinition> catalog, IReadOnlyList<ScreenTemplateDefinition> templates)`
  - Decodes via `FitInspector.DecodeDocument(sourceBytes)` and validates `IsFit` and `HasFileId`.
  - Reads `sport` (`global=12`, `f3`) for `ProfileName` and `file_id` (`global=0`, `f2`) for `ProductId` -> infers generation (`x30` for 530/830/1030 product IDs such as `3121`/`3122`/`2713`/`3570`, `x40` for 540/840/1040, `x50` for 1050; defaults to current selection if unrecognized).
  - Scans all `global=14` messages where `f1 == 1` (enabled), sorts by `f9 == 255` last then `f9` ascending, and maps each into an `EditorScreen`:
    - Carries FIT metadata on `EditorScreen`: `FitSlotIndex` (`ushort?`, `f254`), `FitScreenType` (`byte?`, `f10`), `FitLayoutVariant` (`byte?`, `f8`), `IsContextualFitScreen` (`bool`, `f9 == 255`), and `IsSpecialFitScreen` (`bool`).
    - Picks the best matching template in `screen-templates.json` by `fitFieldCount == f3` and `fitLayoutCode == f8` (or a special/overlay template for non-data `f10` types, including a 0-slot special display when `f3 == 0`).
    - Maps each active `f7[i]` (`0 <= i < f3`, ignoring `65535`) to either a catalog field (by `fitFieldId`) or an unmapped raw FIT field ID stored in `SlotRawFitFieldIds[i]`.
- `FitScreenExportResult ApplyAndEncode(FitDocument originalDoc, string profileName, IReadOnlyList<EditorScreen> screens, IReadOnlyDictionary<int, DataFieldDefinition> fieldsById, IReadOnlyDictionary<string, ScreenTemplateDefinition> templatesById)`
  - Validates that every populated slot resolves to a real `ushort` Garmin FIT field ID (either `field.FitFieldId` or `screen.SlotRawFitFieldIds[slotIndex]`). If any slot uses a catalog field with `FitFieldId == null`, throws/returns a structured validation error so synthetic IDs are never written.
  - Clones `originalDoc.RawMessages` so the in-memory loaded document stays immutable.
  - Updates `sport` (`global=12`, `f3`) to `profileName.Trim()`.
  - Updates `global=14` messages in place:
    - Existing enabled screens (`FitSlotIndex` present): update `f1=1`, `f3` (active slot count), `f6` (custom name if edited), `f7[0..f3-1]` (preserving `f7[f3..9]` or filling `65535`), `f8` (layout code), and `f9` (contiguous display order `0..k`, or `255` if contextual).
    - Deleted imported screens (previously `f1=1`, no longer in `screens`): set `f1=0` and `f9=255` while preserving their slot record.
    - Newly added screens (`FitSlotIndex == null`): claim the first unused `global=14` slot (`f1 == 255`), initialize `f1=1`, `f3`, `f4=[1..10]`, `f6`, `f7`, `f8`, `f9`, `f10` (next available data screen type), `f11=1`, `f12=0`. If no unused slot remains, return a clear error.
    - All disabled (`f1=0`) and remaining unused (`f1=255`) slots and all non-screen messages remain untouched.
  - Encodes via `FitRoundTripper.Encode(updatedMessages)`, re-inspects via `FitInspector.Inspect`, verifies `IsFit && IntegrityOk && HasFileId`, and returns bytes + `FitDiffResult` + FAT32-safe filename.

### 2. Extending `EditorModels.cs` & `field-library.json`
- Add `[JsonPropertyName("fitFieldId")] public int? FitFieldId { get; set; }` to `DataFieldDefinition`.
- Seed verified Edge 830 native IDs in `field-library.json`:
  - `3` -> Cadence
  - `6` -> Distance
  - `13` -> Heart Rate
  - `48` -> Speed
  - `56` -> Timer
  - `62` -> Distance Ahead *(new Navigation field in `field-library.json`)*
  - `79` -> 3s Avg Power
- Extend `EditorScreen` with optional FIT metadata (`FitSlotIndex`, `FitScreenType`, `FitLayoutVariant`, `IsContextualFitScreen`, `SlotRawFitFieldIds`) so JSON layout export/import and non-FIT editing continue working seamlessly with null defaults.
- Extend `EditorValidator.ValidateScreens` (or add a FIT-export validation helper) so when a `.fit` file is loaded, any slot holding a catalog field without a `FitFieldId` emits a clear warning explaining that it cannot be written to `.fit` until its Garmin FIT ID is mapped.

### 3. Screen Editor UI (`/editor`)
- **Header:** Add **Import `.fit`** (`<InputFile>` with `<label>`, max 10 MB) and **Download Edited `.fit`** (visible/enabled when a `.fit` is loaded and has no unmapped-for-FIT errors), plus a status banner showing loaded filename, screen count, or export verification (`CRC-16 OK`, modified message count).
- **Bezel & Slots:**
  - If a slot has a mapped catalog field -> render normally.
  - If a slot has only `SlotRawFitFieldIds[i]` -> render as **`FIT Field #<id>`** with a subtle `RAW FIT` pill so users can see, drag/swap, clear, or replace it with a library field.
  - If a Special Screen has `f3 == 0` (0 overlay fields) -> render a clean special-screen placeholder on the bezel indicating its FIT screen type (`Special Screen #25`, etc.) while still allowing reordering in the Data Screens list.
- **Drag-and-drop swap:** When dragging between two slots, swap both `SlotFieldIds` and `SlotRawFitFieldIds` so raw FIT fields move cleanly too.

## Risks / Trade-offs
- **Unmapped catalog fields on export:** Because only verified Garmin FIT IDs are seeded initially, dragging an unmapped catalog field into an imported `.fit` screen will flag a warning and block `.fit` export until replaced or mapped. *Mitigation:* Clear UI badge/tooltip on mapped vs. unmapped fields when a `.fit` is loaded, and incremental growth of `fitFieldId` entries in `field-library.json` as more profiles are diffed.
- **Special screen template fidelity:** Built-in special screens (`f10 = 25, 32, 38, 44, 57, 74, 104`) have device-defined visuals; showing their overlay slots (`f3` fields) and preserving `f10` ensures safe round-tripping without misidentifying them as custom data grids.
- **Generation differences (x40/x50):** If future Edge generations use different `f7` IDs or additional fields on `global=14`, preserving untouched fields on existing `Mesg` instances and keeping raw `SlotRawFitFieldIds` prevents data corruption.
