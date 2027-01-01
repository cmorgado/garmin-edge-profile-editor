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
