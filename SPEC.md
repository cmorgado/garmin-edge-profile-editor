# SPEC.md — Garmin Edge Activity Profile Editor (Architecture-Agnostic Specification)

## 1. Objective & Scope
Build an application to **inspect, diff, back up, clone, visually design, and safely deploy** Garmin Edge cycling computer activity profiles (`GARMIN/Sports/*.fit`) across the **x30** (Edge 530 / 830 / 1030), **x40** (Edge 540 / 840 / 1040), and **x50** (Edge 1050 / x50) generations.

This specification is intentionally **architecture-agnostic** so it can be implemented as a **Web app** (e.g., ASP.NET Core Blazor, React/Next.js, SvelteKit), **Desktop app** (e.g., .NET MAUI, Tauri, Electron), or **Mobile/Android app** (e.g., Kotlin/Jetpack Compose with USB OTG or SAF file picker).

> **Native fields only (no Connect IQ dependency):** All presets and field definitions use native Garmin Edge data fields only. Connect IQ custom DataFields were intentionally excluded because they cannot be guaranteed to be installed on every device.

---

## 2. Reference Implementation Snapshot (This Repo)
The current reference implementation in this repository uses:
- **Runtime / UI:** .NET 10 ASP.NET Core Blazor Web App (Interactive Server) + **Tailwind CSS v4**
- **FIT SDK:** `Garmin.FIT.Sdk` `21.225.0` (native C# `Decode` and `Encode`)
- **Design System:** Google Stitch — **Telemetry Slate** (`projects/13602663867172060460`)
- **Tests:** xUnit (`tests/EdgeProfileEditor.Core.Tests/`, 14 passing unit tests)
- **Catalogs:** `src/EdgeProfileEditor.Web/wwwroot/data/` (`field-library.json`, `screen-templates.json`, `screen-presets.json`)
- **Brand & Visual Assets:** `src/EdgeProfileEditor.Web/wwwroot/` (`favicon.svg`, 64×64 `favicon.png`, `images/hero-edge-telemetry.png`, `images/feature-editor-preview.png`)

For alternate platforms, swap only the FIT library and file I/O adapter while preserving the exact behavior, safety rules, and JSON schemas below:
- **Web (JS/TS):** `@garmin/fitsdk` + browser File API / backend upload
- **Android (Kotlin/Java):** Garmin FIT Java SDK + Android Storage Access Framework (SAF) / USB OTG
- **Desktop (C#/Rust/TS):** `Garmin.FIT.Sdk`, FIT Java SDK, or FIT Rust/C++ SDK + local filesystem drive scanner

---

## 3. Garmin Edge File & Safety Rules (Mandatory)
1. **Source path:** `GARMIN/Sports/*.fit` (one binary `.fit` file per activity profile, e.g., `CyclingRoad.fit`). Match directory names case-insensitively (`GARMIN`/`Garmin`, `Sports`/`sports`).
2. **Deploy path:** **ALWAYS** write generated/edited `.fit` files to `GARMIN/NewFiles/`. **NEVER** overwrite `GARMIN/Sports/` directly. Reject any deploy call whose target directory ends in `Sports`. On reboot, the Edge validates and imports files from `GARMIN/NewFiles/` into `Sports/`.
3. **Auto-backup rule:** Before deploying changes derived from a file read off a mounted Garmin drive, automatically copy the original `.fit` file into `backups/<yyyyMMdd-HHmmss>/` (append a numeric suffix if two backups occur within the same second).
4. **Dual-mode I/O:**
   - *Direct device mode (USB / local mount / Android SAF):* Scan mounted volumes (including `/Volumes/*` on macOS and removable drives on Windows/Linux), list `GARMIN/Sports/*.fit`, back up to `backups/`, and deploy directly to `GARMIN/NewFiles/`. Also allow opening a custom folder path for testing against a mock `GARMIN/` directory.
   - *File import/export mode (remote web / offline):* Accept `.fit` uploads in memory, inspect/diff/clone/round-trip, and stream the validated `.fit` back for manual copy into `GARMIN/NewFiles/`.
5. **Pre- and post-write verification:**
   - Confirm `isFit == true` and `checkIntegrity() == true` (header size, data size, and trailing CRC-16 checksum).
   - Confirm a `file_id` message (global message `#0`) is present.
   - On disk deploy, re-read the written file and re-verify `isFit`, CRC-16 integrity, and `file_id`.
6. **FAT32-safe filenames:** Strip invalid filename characters, replace spaces with `_`, and ensure a `.fit` extension.

---

## 4. Core FIT Engine Requirements
### 4.1 Raw Message Preservation (Critical)
- Decode using `Decode` and subscribe directly to the raw message event (`MesgEvent`).
- **Store every decoded message in exact original order** — including **undocumented / unknown manufacturer-specific message numbers, raw field numbers, and developer fields**.
- Clone each message on receipt so the SDK cannot mutate stored instances.
- When re-encoding:
  1. Open a **read/write seekable stream** (required so `Encode.Close()` can seek back and patch header data size and CRC).
  2. Use **FIT Protocol v2.0** (`ProtocolVersion.V20`).
  3. Call `Open(stream)`, write every message in original order, then call `Close()`.

### 4.2 Core Modules
1. **`FitInspector`**
   - Decodes bytes/stream into `FitDocument` (ordered raw messages, `OriginalByteLength`, `IsFit`, `IntegrityOk`, `HasFileId`).
   - Projects to structured DTOs (`FitInspectionResult`, `FitMessageDto`, `FitFieldDto`) preserving `Index`, `GlobalMesgNum`, `Name`, `LocalNum`, and every field (`FieldNum`, `Name`, `TypeName`, `DisplayValue`, `ValueCount`, `Values`, `IsDeveloperField`, `DeveloperDataIndex`).
   - Extracts `file_id` metadata (`FileType`, `Manufacturer`, `Product`, `SerialNumber`) and counts undocumented (`unknown*`) messages.
   - Exports inspection results to formatted JSON (`ToJson`).
2. **`FitRoundTripper`**
   - Decodes an input `.fit`, immediately re-encodes with zero edits, re-inspects the output, and runs `FitDiff` between original and output.
   - Returns output bytes, byte counts, message counts, `IntegrityOk`, `HasFileId`, `IsMessageEquivalent`, and the `FitDiffResult`.
3. **`FitDiff`**
   - Compares `before.fit` vs. `after.fit` index-by-index across messages and key-by-key across fields `(IsDeveloperField, DeveloperDataIndex, FieldNum)`.
   - Reports `Added`, `Removed`, `Modified`, and `Unchanged` counts plus per-message and per-field before/after values.
   - Detects mismatched `GlobalMesgNum` at the same index explicitly.
4. **`GarminDriveScanner`**
   - Enumerates mounted drives (and `/Volumes/*` on macOS) and inspects any custom root path for `GARMIN/Sports/*.fit` and `GARMIN/NewFiles/`.
5. **`FitBackupService`**
   - Supports single-file backup and bulk backup of all `GARMIN/Sports/*.fit` files into timestamped folders under `backups/<yyyyMMdd-HHmmss>/`.
   - Lists saved backup snapshots newest-first.
6. **`FitProfileCloner`**
   - Updates the `SportMesg` (`name` field) to a new profile name while preserving every other message and raw field untouched.
   - Re-encodes, verifies CRC-16 + `file_id`, suggests a FAT32-safe filename, and returns the `FitDiffResult`.
7. **`FitDeployService`**
   - Enforces the `GARMIN/NewFiles/` safety block, validates integrity and `file_id`, writes the file, and re-verifies on disk.

---

## 5. Data Catalog Schemas (JSON)
All three catalogs are platform-independent JSON files and can be bundled directly in any web, Android, or desktop build.

### 5.1 `field-library.json` (68 Fields across 12 Categories)
Categories: `Speed`, `Power`, `Heart Rate`, `Cadence`, `Distance`, `Timer`, `Elevation`, `Navigation`, `Lap`, `Graphs`, `Device`, `Workout`.

```json
{
  "id": 13001,
  "name": "Real-Time Stamina",
  "category": "Device",
  "isGraph": false,
  "minSlotSize": "half",
  "description": "Estimated remaining effort capacity (x40+).",
  "supportedGenerations": ["x40", "x50"],
  "exclusiveToGeneration": "x40+"
}
```
- **Properties:**
  - `id` (int): Field catalog identifier (cross-reference native Edge FIT IDs via the Diff Tool).
  - `name` (string): Display name.
  - `category` (string): Accordion group.
  - `isGraph` (bool): True for graph/bar fields (`Heart Rate Graph`, `HR Zone Graph`, `Power Graph`, `Power Zone Graph`, `Elevation Profile`, `Speed Graph`, `Workout Gauge`).
  - `minSlotSize` (`"half"` | `"full"`): Graph/bar fields require `"full"`.
  - `description` (string): Concise subtitle explaining what the field provides (displayed under the field name, included in search, and shown in slot tooltips).
  - `supportedGenerations` (`string[]`): Subset of `["x30", "x40", "x50"]`.
  - `exclusiveToGeneration` (`string | null`): `null` for universal fields, `"x40+"` or `"x50"` for generation-exclusive fields.

- **Current Generation-Exclusive Fields:**
  - **`x40+` (`["x40", "x50"]`):** `13001` Real-Time Stamina, `13002` Power Guide Target, `13003` ClimbPro Free Grade
  - **`x50` (`["x50"]`):** `13004` Road Hazard Alert, `13005` GroupRide Status
  - **Totals:** `x30` = 63 fields · `x40` = 66 fields · `x50` = 68 fields

- **`Workout` Category Fields (all generations):**
  - `12001` Workout Step · `12002` Step Target · `12003` Step Time Left · `12004` Step Dist Left · `12005` Next Step · `12006` Next Step Time · `12007` Workout Gauge (`isGraph: true`, `minSlotSize: "full"`)

### 5.2 `screen-templates.json` (19 Templates)
Covers `data` grids (1–10 fields, Layout A/B variants including `7-field` top-full and `7-field-b` bottom-full) and `special` overlay screens (`Map`, `Elevation`, `ClimbPro`, `Lap Summary`).

```json
{
  "templateId": "7-field-b",
  "name": "7 Fields (Bottom Full)",
  "category": "data",
  "fitLayoutCode": 1,
  "fitFieldCount": 7,
  "gridColumns": "1fr 1fr",
  "hasOverlay": false,
  "slots": [
    { "slotIndex": 0, "size": "half" },
    { "slotIndex": 6, "size": "full", "gridColumn": "1 / span 2" }
  ]
}
```

### 5.3 `screen-presets.json` (4 Preconfigured Native Presets)
```json
{
  "presetId": "race",
  "name": "Race",
  "subtitle": "4-row, 7-field high-contrast layout: 3s Avg Power hero, Lap Time, Last Lap Time, Heart Rate, Speed, Cadence, and Timer.",
  "badge": "Preset",
  "templateId": "7-field",
  "recommendedTheme": "dark",
  "slotFieldIds": { "0": 2002, "1": 6003, "2": 9002, "3": 3001, "4": 1001, "5": 4001, "6": 6001 }
}
```
Included presets:
1. **`Race`** (`7-field`): `3s Avg Power` (hero), `Lap Time`, `Last Lap Time`, `Heart Rate`, `Speed`, `Cadence`, `Timer`.
2. **`Training Circuit`** (`7-field-b`): `3s Avg Power`, `Normalized Power (NP)`, `Lap Time`, `Heart Rate`, `Speed`, `Cadence`, `Timer` (full-width bottom).
3. **`Training`** (`7-field-b`, no lap items): `3s Avg Power`, `Normalized Power (NP)`, `Heart Rate`, `Distance`, `Speed`, `Cadence`, `Timer` (full-width bottom).
4. **`Training Plan`** (`7-field`, badge `Workout`): `3s Avg Power` (hero), `Step Time Left`, `Step Target`, `Next Step`, `Heart Rate`, `Speed`, `Cadence`.

---

## 6. Screens & User Flows
The app has five screens inside a fixed sidebar shell (brand icon + bottom deploy safety reminder: *Deploy via `GARMIN/NewFiles/` only — never overwrite `Sports/` directly*):

1. **Home / Feature Showcase (`/`)**
   - Hero section with `Edge x30 · x40 · x50` badge, value proposition, CTA buttons (**Open Screen Editor**, **Inspect a .fit File**, **Device & Backups**), and `hero-edge-telemetry.png` visual.
   - 4-card safety & compatibility strip (`NewFiles/ Only`, `Auto-Backups`, `CRC-16 Verified`, `Native Fields Only`).
   - Visual Screen Editor spotlight featuring `feature-editor-preview.png` and preset chips (`Race`, `Training Circuit`, `Training`, `Training Plan`).
   - 4-module feature grid linking to `/inspector`, `/diff`, `/device`, and `/editor`.
   - 3-step safe workflow summary (`Scan & Back Up` → `Inspect, Clone & Design` → `Deploy to NewFiles/`).
2. **Inspector & Round-Trip (`/inspector`)**
   - Upload `.fit` profile (max 10 MB).
   - 4-card KPI strip: File (name + bytes), Integrity & CRC-16 (`Valid FIT` / `CRC Error` + `file_id present`), Messages (total + undocumented count), Device Metadata (manufacturer, product, serial).
   - Actions: **Round-Trip & Download .fit** (shows verification banner comparing original vs. output bytes/messages/CRC/diff) and **Download JSON Dump**.
   - Searchable decoded message table (filter by message name, global `#`, field name, field `#`, value, plus **Unknown only** toggle).
3. **Diff Tool (`/diff`)**
   - Dual uploaders (`before.fit` and `after.fit`).
   - Status chip summary bar (`Added`, `Removed`, `Modified`, `Unchanged`) + **Show changes only** toggle (default on).
   - Nested field-level diff table tinted by status (emerald/rose/amber).
4. **Device & Backups (`/device`)**
   - Auto-scan mounted Garmin drives + **Rescan Drives** + custom folder path loader.
   - Profile list (`GARMIN/Sports/*.fit`) with **Select to Clone**, **Backup**, and **Backup All Profiles**.
   - **Clone Profile & Safe Deploy**: works from a mounted drive file or uploaded `.fit`; edit new profile name & output filename; **Generate Clone** (CRC-16 + diff verified), **Download .fit**, and **Deploy to `GARMIN/NewFiles/`** (auto-backs up original if sourced from a drive).
   - **Backup Snapshots** history list (`backups/<timestamp>/`).
5. **Visual Screen Editor (`/editor`)**
   - **Top Header:** Editable profile name, **Generation selector (`x30` | `x40` | `x50`)**, validation warning badge, **Export Layout JSON**, **Reset**.
   - **Left Panel — Field Library:** Searchable (name, category, description, ID) collapsible category accordion of **draggable** field pills. Each pill shows its name, **description subtitle**, field ID, `GRAPH` badge (if `isGraph`), and amber **`x40+ only` / `x50 only`** badge (if `exclusiveToGeneration` is set). Filtered by the active generation.
   - **Center Panel — Scaled Edge Bezel Canvas:** Displays dynamic bezel label (`EDGE X30` / `EDGE X40` / `EDGE X50`), **Day / Dark** preview toggle (preserved when adding presets so presets match the default screen), active screen indicator dots & prev/next arrows, overlay preview for special screens, and droppable CSS Grid slots.
     - **Drag-and-drop only** for editing active screen slots: drop fields from the library into slots, drag between slots to swap positions, clear with `✕`.
     - Hover tooltip shows field description (or warning message).
     - Validation banners appear below the bezel for any active-screen warnings.
   - **Right Panel:**
     - **Data Screens:** Add, rename, reorder (`↑`/`↓`), delete screens, with per-screen warning counts.
     - **Preconfigured Presets:** One-click **Add Screen** + inline **Edit** (customize preset name, description, template, and slot fields via generation-filtered dropdowns, with **Save Preset** / **Cancel**).
     - **Layout Templates:** Miniature CSS Grid thumbnails for all Data Grids (1–10 fields) and Special Screens.

### Exported Layout JSON Format
```json
{
  "ProfileName": "Road",
  "Generation": "x30",
  "ExportedUtc": "2027-01-01T17:50:00Z",
  "Screens": [
    {
      "Id": "00000000-0000-0000-0000-000000000000",
      "Name": "Primary",
      "TemplateId": "6-field-b",
      "SlotFieldIds": { "0": 2001, "1": 1001 }
    }
  ]
}
```

---

## 7. Validation Rules
Run across all screens whenever fields, templates, or generation change:
1. **Graph/Full-width rule:** If `(field.isGraph || field.minSlotSize == "full")` AND `slot.size == "half"`, emit a warning that the device may reject or truncate the field.
2. **Generation compatibility rule:** If `!field.supportsGeneration(selectedGeneration)`, emit a warning naming the field, selected generation, and supported generations.

---

## 8. Design System Tokens — Telemetry Slate
- **Canvas:** `#0B1120` · **Surface Lowest (Sidebar):** `#080E1D` · **Surface Card:** `#111827` · **Surface Low (Table headers):** `#151B2B` · **Surface High (Hover):** `#242A3A`
- **Borders:** `1px solid #1E293B` (subtle), `#334155` (strong)
- **Accents:** Primary `#0EA5E9` / Bright `#38BDF8` / Soft `#89CEFF`
- **Semantic Status Chips** (10% opacity fill, 30% opacity border):
  - Emerald `#10B981` (`Valid FIT`, `CRC-16 OK`, `Added`, `0 warnings`)
  - Amber `#F59E0B` (`unknown_*`, `Modified`, generation-exclusive badges, validation warnings, deploy safety card)
  - Rose `#F43F5E` (`CRC Error`, `Removed`, errors)
- **Typography:** `Inter` (UI) + `JetBrains Mono` with `tabular-nums` (FIT IDs, byte sizes, numeric telemetry values, file paths).
- **Favicon & Brand Mark:** Rounded dark-slate tile with stylized GPS bike-computer bezel and colored telemetry grid blocks (`#0EA5E9` / `#38BDF8` hero, `#10B981`, `#F59E0B`). Provide both scalable `favicon.svg` and 64×64 RGBA `favicon.png` referenced with cache-busting / fingerprinted URLs.

---

## 9. Acceptance Tests (Parity Checklist for Any New Platform)
1. **Inspect:** Reads `file_id`, known messages, and undocumented `unknown_*` messages (with raw field numbers) and exports valid JSON.
2. **Round-trip:** Decode → re-encode with zero edits preserves all known/unknown messages, passes CRC-16 integrity, contains `file_id`, and produces a zero-change diff.
3. **Diff:** Accurately reports `Added`, `Removed`, `Modified`, and `Unchanged` messages and fields (including developer fields).
4. **Invalid input:** Gracefully reports non-FIT bytes on inspect and rejects them on round-trip/deploy.
5. **Drive scan:** Detects `GARMIN/Sports/*.fit` case-insensitively and resolves `GARMIN/NewFiles/`.
6. **Backup:** Copies single or all `.fit` files into collision-safe `backups/<yyyyMMdd-HHmmss>/` folders and lists snapshots newest-first.
7. **Clone:** Updates `SportMesg` name while preserving all other raw messages, passes CRC-16 + `file_id`, and generates a FAT32-safe filename.
8. **Deploy safety:** Writes verified `.fit` files to `GARMIN/NewFiles/`, re-verifies on disk, refuses direct writes to `GARMIN/Sports/`, and rejects corrupt bytes.
9. **Editor validation:** Flags graph/full-width fields inside half-width slots and flags fields unsupported on the selected generation (`x30` / `x40` / `x50`).

---

## 10. Deployment & CI/CD (Containerization)
- **Multi-stage, multi-arch `Dockerfile` (`linux/amd64`, `linux/arm64`):**
  1. Build stage for frontend CSS assets (`--platform=$BUILDPLATFORM node:22-alpine`, Tailwind CSS v4).
  2. Build/publish stage for application binary (`--platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:10.0`, `Release`, `-p:UseAppHost=false` for portable IL output).
  3. Minimal non-root runtime stage (`mcr.microsoft.com/dotnet/aspnet:10.0`, matches `$TARGETPLATFORM`, port `8080`, writable `/app/backups` directory).
- **Compose (`docker-compose.yml`):** Exposes `8080:8080` and persists backups via `./backups:/app/backups`.
- **Automated image publishing (`.github/workflows/docker-publish.yml`):** On every push to `main` (and manual `workflow_dispatch`), builds multi-arch images (`linux/amd64,linux/arm64`) with QEMU + Buildx + GHA layer caching and publishes `:latest` and `:sha-<commit>` tags to `ghcr.io/cmorgado/garmin-edge-profile-editor` using the built-in `GITHUB_TOKEN`.
- **Public repo note:** Public repositories allow unauthenticated pulls once the GHCR package visibility is set to **Public** in GitHub Package settings.
