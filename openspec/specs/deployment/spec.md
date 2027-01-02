# deployment Specification

## Purpose
Package and publish the application as a repeatable, non-root Docker container image updated automatically on pushes to `main` and versioned release tags.

## Requirements

### Requirement: Multi-Stage Docker Image
The repository SHALL provide a multi-stage, multi-architecture (`linux/amd64`, `linux/arm64`) `Dockerfile` that compiles Tailwind CSS v4, publishes `EdgeProfileEditor.Web` in `Release` mode without a platform-specific apphost, and runs as a non-root user on port `8080` with a writable `/app/backups` directory so the same image runs natively on x86_64 hosts, 64-bit Raspberry Pi devices, and Apple Silicon (M-series) Macs.

#### Scenario: Running via Docker Compose
- **WHEN** a user runs `docker compose up -d` on `linux/amd64` or `linux/arm64` (Raspberry Pi 64-bit / macOS M-series)
- **THEN** Docker pulls the native architecture variant and the container serves the web app on `http://localhost:8080`, persisting backups to `./backups`.

### Requirement: Automated GHCR Publishing
GitHub Actions SHALL build and publish multi-architecture (`linux/amd64`, `linux/arm64`) Docker images to `ghcr.io/cmorgado/garmin-edge-profile-editor` on every push to `main` (`latest` and `sha-<commit>`) and on `v*` tags (semver version tags).

#### Scenario: Pushing a release tag
- **WHEN** a `v0.1.0` tag is pushed to GitHub
- **THEN** the workflow builds and pushes `0.1.0`, `0.1`, and `sha-<commit>` image tags to GHCR.
