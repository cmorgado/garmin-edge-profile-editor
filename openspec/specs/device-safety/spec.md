# device-safety Specification

## Purpose
Safely scan mounted Garmin Edge drives, back up original activity profiles, clone profiles with new names, and deploy validated `.fit` files exclusively to `GARMIN/NewFiles/`.

## Requirements

### Requirement: Mounted Drive Scanning
The drive scanner SHALL locate directories containing `GARMIN/Sports/` case-insensitively across mounted drives (including `/Volumes/*` on macOS) and custom user-supplied paths, resolving `GARMIN/NewFiles/` as the deploy path.

#### Scenario: Scanning a mock Garmin drive
- **WHEN** a directory containing `GARMIN/Sports/*.fit` is inspected
- **THEN** the scanner lists all `.fit` profile files with size and timestamp and resolves `GARMIN/NewFiles/`.

### Requirement: Timestamped Backups
The backup service SHALL copy single or all `GARMIN/Sports/*.fit` files into collision-safe timestamped directories under `backups/<yyyyMMdd-HHmmss>/` and list snapshots newest-first.

#### Scenario: Backing up all profiles
- **WHEN** a user triggers backup on a detected drive
- **THEN** every `.fit` file in `GARMIN/Sports/` is copied into a new timestamped folder under `backups/` and returned in snapshot listings.

### Requirement: Profile Cloning
The profile cloner SHALL update the `SportMesg` name field while preserving every other raw message and field untouched, re-encode with CRC-16 finalization, and generate a FAT32-safe `.fit` filename.

#### Scenario: Cloning an activity profile
- **WHEN** a valid `.fit` profile is cloned with a new name such as `"Endurance 200k"`
- **THEN** the output passes CRC-16 integrity, contains `file_id`, suggests `Endurance_200k.fit`, and reports only the name modification in the diff.

### Requirement: Safe Deployment to NewFiles
The deploy service SHALL write `.fit` files exclusively to `GARMIN/NewFiles/`, refuse any target directory ending in `Sports`, validate `IsFit`/`IntegrityOk`/`HasFileId` before writing, and re-verify the written file on disk.

#### Scenario: Refusing direct write to Sports
- **WHEN** deployment targets a directory named `Sports`
- **THEN** the deploy service throws `InvalidOperationException` and does not modify disk.

#### Scenario: Deploying a valid profile
- **WHEN** valid FIT bytes are deployed to `GARMIN/NewFiles/`
- **THEN** the directory is created if needed, the file is written, and post-write integrity verification succeeds.

#### Scenario: Auto-backup before drive deploy
- **WHEN** deploying changes derived from a profile read off a mounted Garmin drive
- **THEN** the original file is automatically backed up to `backups/<timestamp>/` before deploying.
