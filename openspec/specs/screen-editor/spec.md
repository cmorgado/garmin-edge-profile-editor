# screen-editor Specification

## Purpose
Provide a visual Edge screen layout editor using native Garmin Edge data fields only, supporting generation filtering (`x30`, `x40`, `x50`), drag-and-drop slot editing, editable native presets, and compatibility validation.

## Requirements

### Requirement: Native Data Field Catalog with Subtitles
The field catalog SHALL store categorized native data fields (no Connect IQ dependency), each with `id`, `name`, `category`, `isGraph`, `minSlotSize`, `description` subtitle, `supportedGenerations`, and `exclusiveToGeneration`.

#### Scenario: Searching and viewing field details
- **WHEN** a user browses or searches the Field Library
- **THEN** each pill shows its name, description subtitle, field ID, `GRAPH` badge if applicable, and amber `x40+ only` / `x50 only` badge for generation-exclusive fields.

### Requirement: Generation Filtering and Validation
The editor SHALL allow selecting a specific Garmin Edge device model (grouped across Legacy, `x30`, `x40`, and `x50`/`x60` from the generated official Garmin device layout catalog), automatically deriving the active generation (`x30`, `x40`, or `x50`) to filter available data fields, updating the bezel label, screen aspect ratio, and available layout templates to match the selected device, and warning if an active screen contains unsupported or undersized fields.

#### Scenario: Switching down a generation
- **WHEN** a screen holds `Real-Time Stamina` (`x40+`) and the user selects `x30`
- **THEN** `Real-Time Stamina` is hidden from the library and the validator emits a generation compatibility warning.

#### Scenario: Graph field in half-width slot
- **WHEN** a field with `isGraph == true` or `minSlotSize == "full"` is placed in a `half` slot
- **THEN** the validator emits an amber slot-size warning.

#### Scenario: Selecting Edge 830 and viewing 6-field layouts
- **WHEN** a user selects `Edge 830` in the Screen Editor
- **THEN** the layout picker displays the 15 official Edge 830 data layouts (plus special screens), where `6 Fields A` renders 5 rows (`1, 1, 1, 1, 2` columns) and `6 Fields B` renders 4 rows (`2, 1 [2x height], 1, 2` columns).

#### Scenario: Switching from Edge 1040 to Edge 830
- **WHEN** a user switches from `Edge 1040` (`x40`, 24 layouts) to `Edge 830` (`x30`, 15 layouts)
- **THEN** `x40+`-only fields (such as `Real-Time Stamina`) are hidden from the library and flagged by validation, and any active screen using a 1040-only C-variant template gracefully falls back to a matching field-count template on Edge 830 without losing slot assignments.

### Requirement: Drag-and-Drop Active Slot Editing
Active screen slots on the scaled Edge bezel SHALL be edited exclusively via drag-and-drop (drop from library, drag between slots to swap, clear with `✕`) while preserving the current Day/Dark bezel mode when adding presets.

#### Scenario: Adding a preset screen
- **WHEN** a user clicks **Add Screen** on a preset (`Race`, `Training Circuit`, `Training`, or `Training Plan`)
- **THEN** a new pre-filled screen is added using the active Day/Dark preview mode and becomes selected.

### Requirement: Inline Preset Customization
Users SHALL be able to edit a preset's name, description, template, and slot field assignments inline via generation-filtered dropdowns and save the customized preset for reuse.

#### Scenario: Editing a preset
- **WHEN** a user clicks **Edit** on a preset, changes a slot field, and clicks **Save Preset**
- **THEN** subsequent **Add Screen** clicks for that preset apply the updated configuration.

### Requirement: Self-Contained FIT Profile Import in Screen Editor
The Screen Editor SHALL provide an **Import `.fit`** action that loads an existing Garmin Edge `.fit` activity profile directly into the editor, populating the profile name, inferring the Edge generation from `file_id.product` when recognized, and rendering all enabled screens (both Data Screens and Special Screens with their overlay slots) in display order.

#### Scenario: Uploading an existing Edge profile
- **WHEN** a user uploads a valid `.fit` profile in `/editor` (e.g., an Edge 830 profile named `CICLOCROSS`)
- **THEN** the profile name updates to `CICLOCROSS`, generation selects `x30`, all enabled screens appear in display order with their mapped fields, and a status banner confirms the import.

#### Scenario: Importing a profile with Special Screens
- **WHEN** an uploaded `.fit` profile includes enabled Special Screens (such as Map or Elevation with 2 overlay fields or 0-field built-in pages)
- **THEN** those screens appear in their original display order, show their overlay slots when `f3 > 0`, and retain their original FIT screen type (`f10`) for export.

### Requirement: Bidirectional Native FIT Field ID Mapping and Unmapped Field Preservation
The field catalog SHALL support an optional `fitFieldId` (`int?`) on each `DataFieldDefinition` to map between Garmin binary FIT field IDs and catalog entries, and the Screen Editor SHALL display any unmapped binary FIT field ID as a raw placeholder (e.g., `FIT Field #<id>`) that can be kept, moved, replaced, and exported without loss.

#### Scenario: Displaying known and unknown FIT fields from an uploaded profile
- **WHEN** an imported screen contains both verified mapped IDs (e.g., `62` Distance Ahead, `13` Heart Rate, `6` Distance, `79` 3s Avg Power, `3` Cadence, `56` Timer) and an unmapped ID (e.g., `409`)
- **THEN** mapped IDs render with their catalog names and descriptions, and `409` renders as `FIT Field #409` with its raw ID preserved for round-trip export.

### Requirement: Safe Edited FIT Export from Screen Editor
When a `.fit` profile is loaded in the Screen Editor, the editor SHALL provide a **Download Edited `.fit`** action that writes edited screens and profile name back into the loaded `FitDocument`, verifies CRC-16 and `file_id`, and blocks or warns against exporting catalog fields that lack a verified `fitFieldId`.

#### Scenario: Exporting an edited FIT profile
- **WHEN** a user modifies fields or screen order on an imported `.fit` profile using mapped or preserved FIT field IDs and clicks **Download Edited `.fit`**
- **THEN** a CRC-16 verified `.fit` file with a FAT32-safe filename is downloaded for manual deployment to `GARMIN/NewFiles/`, and a status banner reports verification results.

#### Scenario: Attempting to export a catalog field without a verified FIT ID
- **WHEN** an active screen on an imported `.fit` profile contains a catalog field whose `fitFieldId` is `null`
- **THEN** the validator emits a clear warning naming the field and the editor prevents writing synthetic catalog IDs into the exported `.fit` file.

### Requirement: Proportional Row-Height Grid Rendering
Screen layout templates SHALL support proportional CSS Grid row sizing (`gridRows`) and optional slot row spans (`gridRow`), and both the active Edge bezel preview and miniature template thumbnails SHALL render true proportional row heights (such as 2x-height hero rows on `3B`, `4B`, `5B`, `6B`, and `7B`).

#### Scenario: Rendering a 2x-height hero slot
- **WHEN** a user selects `6 Fields B` on `Edge 830`
- **THEN** row 2 renders at twice the vertical height of rows 1, 3, and 4 on both the bezel canvas and the miniature template picker thumbnail, and its full-width slot accepts graph fields without emitting a half-width slot warning.
