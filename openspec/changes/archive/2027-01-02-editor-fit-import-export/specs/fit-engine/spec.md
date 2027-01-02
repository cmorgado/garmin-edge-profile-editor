# fit-engine Delta Specification

## ADDED Requirements

### Requirement: Screen Configuration Extraction from Activity Profiles
The FIT engine SHALL extract Garmin Edge screen configuration records from `global=14` messages inside a decoded `FitDocument`, preserving each slot's message index (`f254`), enabled state (`f1`), active field count (`f3`), optional custom name (`f6`), raw Garmin field ID array (`f7`), layout variant (`f8`), display order (`f9`), and screen type (`f10`), along with profile name (`sport` `global=12`, `f3`) and device product ID (`file_id` `global=0`, `f2`).

#### Scenario: Extracting enabled screens in display order
- **WHEN** a valid Garmin Edge `.fit` activity profile containing `global=14` messages (enabled `f1=1`, disabled `f1=0`, and unused `f1=255`) is parsed
- **THEN** the extractor returns all enabled screens ordered by `f9` (with contextual `f9=255` screens placed after ordered screens), captures each screen's first `f3` active raw Garmin field IDs from `f7`, and leaves disabled and unused slots flagged for preservation.

#### Scenario: Rejecting non-FIT or missing-file-id inputs
- **WHEN** invalid bytes or a FIT file without `file_id` are passed to screen extraction
- **THEN** extraction fails gracefully without throwing unhandled exceptions or corrupting state.

### Requirement: Non-Destructive Screen Patching and Re-Encoding
The FIT engine SHALL patch edited screen configurations and profile name back into a copy of the original raw `FitDocument` messages, updating only `sport` (`global=12`, name `f3`) and the affected `global=14` screen slots while preserving all other messages, disabled/unused screen slots, and unedited raw fields verbatim, then re-encoding via FIT Protocol v2.0 with CRC-16 and `file_id` verification.

#### Scenario: Editing a slot field and reordering screens
- **WHEN** a user swaps or replaces a data field on an imported screen and changes screen order, then exports `.fit`
- **THEN** the corresponding `global=14` messages reflect the updated `f3`, `f7`, `f8`, `f9`, and `f6` values, all disabled (`f1=0`) and unused (`f1=255`) slots and all non-screen messages remain unchanged, and the output passes `IsFit`, CRC-16 `IntegrityOk`, and `HasFileId` checks.

#### Scenario: Adding or removing a screen in an imported profile
- **WHEN** a user adds a new screen or deletes an existing imported screen and exports `.fit`
- **THEN** an added screen claims an available unused `global=14` slot (`f1=255`) with `f1=1`, a deleted imported screen is marked disabled (`f1=0`, `f9=255`), and remaining enabled screens receive contiguous `f9` display orders.
