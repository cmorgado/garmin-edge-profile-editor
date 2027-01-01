# deployment Specification

## Purpose
Package and publish the application as a repeatable, non-root Docker container image updated automatically on pushes to `main` and versioned release tags.

## Requirements

### Requirement: Multi-Stage Docker Image
The repository SHALL provide a multi-stage `Dockerfile` that compiles Tailwind CSS v4, publishes `EdgeProfileEditor.Web` in `Release` mode, and runs as a non-root user on port `8080` with a writable `/app/backups` directory.

#### Scenario: Running via Docker Compose
- **WHEN** a user runs `docker compose up -d`
- **THEN** the container serves the web app on `http://localhost:8080` and persists backups to `./backups`.

### Requirement: Automated GHCR Publishing
GitHub Actions SHALL build and publish the Docker image to `ghcr.io/cmorgado/garmin-edge-profile-editor` on every push to `main` (`latest` and `sha-<commit>`) and on `v*` tags (semver version tags).

#### Scenario: Pushing a release tag
- **WHEN** a `v0.1.0` tag is pushed to GitHub
- **THEN** the workflow builds and pushes `0.1.0`, `0.1`, and `sha-<commit>` image tags to GHCR.
