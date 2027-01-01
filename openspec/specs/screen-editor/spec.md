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
The editor SHALL allow selecting between `x30`, `x40`, and `x50`, filter available fields to the selected generation, update the bezel label dynamically, and warn if an active screen contains unsupported or undersized fields.

#### Scenario: Switching down a generation
- **WHEN** a screen holds `Real-Time Stamina` (`x40+`) and the user selects `x30`
- **THEN** `Real-Time Stamina` is hidden from the library and the validator emits a generation compatibility warning.

#### Scenario: Graph field in half-width slot
- **WHEN** a field with `isGraph == true` or `minSlotSize == "full"` is placed in a `half` slot
- **THEN** the validator emits an amber slot-size warning.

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
