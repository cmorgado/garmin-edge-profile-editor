# screen-editor Delta Specification

## MODIFIED Requirements

### Requirement: Generation Filtering and Validation
The editor SHALL allow selecting a specific Garmin Edge device model (grouped across Legacy, `x30`, `x40`, and `x50`/`x60` from the generated official Garmin device layout catalog), automatically deriving the active generation (`x30`, `x40`, or `x50`) to filter available data fields, updating the bezel label, screen aspect ratio, and available layout templates to match the selected device, and warning if an active screen contains unsupported or undersized fields.

#### Scenario: Selecting Edge 830 and viewing 6-field layouts
- **WHEN** a user selects `Edge 830` in the Screen Editor
- **THEN** the layout picker displays the 15 official Edge 830 data layouts (plus special screens), where `6 Fields A` renders 5 rows (`1, 1, 1, 1, 2` columns) and `6 Fields B` renders 4 rows (`2, 1 [2x height], 1, 2` columns).

#### Scenario: Switching from Edge 1040 to Edge 830
- **WHEN** a user switches from `Edge 1040` (`x40`, 24 layouts) to `Edge 830` (`x30`, 15 layouts)
- **THEN** `x40+`-only fields (such as `Real-Time Stamina`) are hidden from the library and flagged by validation, and any active screen using a 1040-only C-variant template gracefully falls back to a matching field-count template on Edge 830 without losing slot assignments.

## ADDED Requirements

### Requirement: Proportional Row-Height Grid Rendering
Screen layout templates SHALL support proportional CSS Grid row sizing (`gridRows`) and optional slot row spans (`gridRow`), and both the active Edge bezel preview and miniature template thumbnails SHALL render true proportional row heights (such as 2x-height hero rows on `3B`, `4B`, `5B`, `6B`, and `7B`).

#### Scenario: Rendering a 2x-height hero slot
- **WHEN** a user selects `6 Fields B` on `Edge 830`
- **THEN** row 2 renders at twice the vertical height of rows 1, 3, and 4 on both the bezel canvas and the miniature template picker thumbnail, and its full-width slot accepts graph fields without emitting a half-width slot warning.
