# screen-editor Delta Specification

## ADDED Requirements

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
