# Proposal: Editor FIT Import & Export

## Why
Users can currently upload a `.fit` activity profile to inspect, diff, or clone its name, and separately design screen layouts in the Visual Screen Editor (`/editor`) and export Layout JSON—but there is no way to load an existing `GARMIN/Sports/*.fit` profile into `/editor`, visually inspect and modify its configured screens and data fields, and download an updated `.fit` file.

## What Changes
- **Self-contained `.fit` import in `/editor`:** Add an **Import `.fit`** action to the Visual Screen Editor header that decodes an uploaded `.fit` profile, retains the full raw `FitDocument` in editor state, auto-populates the profile name (from `sport` message `global=12`) and Edge generation (from `file_id.product` when recognized), and loads all enabled screens (`global=14`, `f1 == 1`) in display order (`f9`).
- **Enabled Data & Special Screens with background preservation:** Display both Data Screens and Special Screens (showing overlay slots when `f3 > 0`) in display order, while silently preserving disabled (`f1 == 0`), unused (`f1 == 255`), and all non-screen FIT messages untouched in the backing `FitDocument`.
- **Bidirectional Garmin FIT field ID mapping:** Extend `DataFieldDefinition` and `field-library.json` with an optional `fitFieldId` mapping (seeding verified native IDs from real Edge 830 profile data, including adding `Distance Ahead`), and display unmapped Garmin FIT IDs gracefully as `FIT Field #<id>` so they can be viewed, moved, replaced, or preserved verbatim without data loss.
- **Safe `.fit` export from `/editor`:** Add a **Download Edited `.fit`** action (when a `.fit` profile is loaded) that patches only `sport.name` and the modified/reordered/added/removed `global=14` screen slots in the original `FitDocument`, re-encodes with FIT Protocol v2.0 + CRC-16 + `file_id` verification, and streams a FAT32-safe `.fit` file ready for manual copy to `GARMIN/NewFiles/`.

## Capabilities

### New Capabilities
*(None — extends existing `fit-engine` and `screen-editor` capabilities.)*

### Modified Capabilities
- `fit-engine`: Add screen configuration decoding (`global=14` -> structured screen descriptors) and in-place patching back into a raw `FitDocument` with CRC-16 and `file_id` verification.
- `screen-editor`: Add self-contained `.fit` import/export in `/editor`, `fitFieldId` catalog mapping, unmapped `FIT Field #<id>` rendering and round-trip preservation, and export safety validation against unmapped synthetic catalog IDs.

## FIT Safety & Edge Generation Impact
- **FIT Safety (`GARMIN/NewFiles/`, backups, CRC-16):**
  - Does **not** write to `GARMIN/Sports/` directly; exported `.fit` files are downloaded by the browser for placement in `GARMIN/NewFiles/`.
  - All non-screen messages (`file_id`, zones, alerts, map settings, power curves, etc.), disabled/unused screen slots, and unknown raw fields are preserved verbatim.
  - Every exported `.fit` is re-encoded via `FitRoundTripper.Encode` and verified for `IsFit`, CRC-16 `IntegrityOk`, and `HasFileId` before download.
  - Export guards against writing synthetic catalog IDs (`1001`, `2001`, etc.) into binary `.fit` files when a catalog field does not yet have a verified `fitFieldId`.
- **Edge Generation Compatibility (`x30`, `x40`, `x50`):**
  - Verified against real Edge 830 (`product=3122`, `x30`) profile binary structure (`global=14` screen slots).
  - Auto-detects `x30` / `x40` / `x50` from known `file_id.product` IDs while keeping the manual generation toggle available.
  - Unmapped field IDs and generation-specific screen types (`f10`) are preserved as raw numeric IDs so `x40` and `x50` profiles remain non-destructive even before every generation-specific field ID is cataloged.
