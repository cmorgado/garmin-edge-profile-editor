# fit-engine Delta Specification

## ADDED Requirements

### Requirement: Device Model Inference from FIT file_id Product
The FIT screen codec SHALL map known Garmin Edge `file_id.product` IDs to both the exact `DeviceId` (e.g., `3122` -> `edge830`, `3121` -> `edge530`, `3843` -> `edge1040`, `4061` -> `edge540`, `4062` -> `edge840`, `4440` -> `edge1050`) and the generation (`x30`, `x40`, `x50`), and resolve imported `global=14` screen templates (`f3`, `f8`) against that device's official layout catalog when available.

#### Scenario: Importing an Edge 830 profile with 6-field Layout A
- **WHEN** a `.fit` profile with `file_id.product == 3122` and an enabled `global=14` data screen having `f3 == 6` and `f8 == 0` is extracted
- **THEN** `FitScreenCodec.Extract` infers `InferredDeviceId == "edge830"` and `InferredGeneration == "x30"`, and resolves the screen to Edge 830's `6 Fields A` template (`5 rows`, slots 0–3 full-width, slots 4–5 half-width).
