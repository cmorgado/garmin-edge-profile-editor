# fit-engine Specification

## Purpose
Decode, inspect, round-trip, and diff Garmin Edge `.fit` activity profile files while faithfully preserving all known, unknown/undocumented, and developer fields.

## Requirements

### Requirement: Raw FIT Message Preservation
The FIT engine SHALL decode files using a raw message listener (`MesgEvent`) and store every message in exact original order without dropping unknown messages, raw field numbers, or developer fields.

#### Scenario: Inspecting a file with undocumented messages
- **WHEN** a `.fit` file containing `file_id`, `sport`, and an undocumented message (e.g., global `#250`) is inspected
- **THEN** the inspection result includes every message in order, counts undocumented messages, exposes `file_id` metadata, and exports valid JSON.

### Requirement: CRC-Safe Round-Trip Encoding
The FIT engine SHALL re-encode raw message lists using FIT Protocol v2.0 into a seekable read/write stream, finalize header size and trailing CRC-16 checksum via `Encode.Close()`, and verify output integrity.

#### Scenario: Zero-edit round-trip
- **WHEN** a valid `.fit` file is decoded and immediately re-encoded with zero edits
- **THEN** the output passes CRC-16 integrity, contains `file_id`, preserves the exact message count and unknown fields, and produces a zero-change diff.

### Requirement: Message and Field Diffing
The FIT engine SHALL compare `before.fit` and `after.fit` index-by-index across messages and key-by-key across standard and developer fields, classifying each as `Added`, `Removed`, `Modified`, or `Unchanged`.

#### Scenario: Comparing modified profiles
- **WHEN** `before.fit` and `after.fit` differ in a message field value, extra field, or trailing message
- **THEN** the diff result reports exact before/after values and accurate summary counts.

### Requirement: Invalid FIT Handling
The FIT engine SHALL reject or safely flag non-FIT or corrupted byte inputs without throwing unhandled exceptions during inspection.

#### Scenario: Inspecting non-FIT bytes
- **WHEN** arbitrary non-FIT bytes are passed to `FitInspector.Inspect`
- **THEN** `IsFit`, `IntegrityOk`, and `HasFileId` are `false` and `MessageCount` is `0`.

#### Scenario: Round-tripping non-FIT bytes
- **WHEN** arbitrary non-FIT bytes are passed to `FitRoundTripper.RoundTrip`
- **THEN** an `InvalidDataException` is thrown.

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

### Requirement: Device Model Inference from FIT file_id Product
The FIT screen codec SHALL map known Garmin Edge `file_id.product` IDs to both the exact `DeviceId` (e.g., `3122` -> `edge830`, `3121` -> `edge530`, `3843` -> `edge1040`, `4061` -> `edge540`, `4062` -> `edge840`, `4440` -> `edge1050`) and the generation (`x30`, `x40`, `x50`), and resolve imported `global=14` screen templates (`f3`, `f8`) against that device's official layout catalog when available.

#### Scenario: Importing an Edge 830 profile with 6-field Layout A
- **WHEN** a `.fit` profile with `file_id.product == 3122` and an enabled `global=14` data screen having `f3 == 6` and `f8 == 0` is extracted
- **THEN** `FitScreenCodec.Extract` infers `InferredDeviceId == "edge830"` and `InferredGeneration == "x30"`, and resolves the screen to Edge 830's `6 Fields A` template (`5 rows`, slots 0–3 full-width, slots 4–5 half-width).
