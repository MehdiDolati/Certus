# Local Development Startup

## Status

Active

## Overview

Starting the Dashboard with the Visual Studio Development launch profile should prepare its local SQL Server dependency automatically so developers can use F5 without manually starting the database container.

## Requirements

- FR-001: On Development startup, locate the repository Docker Compose file and ensure the `sqlserver` service is running and healthy before database migrations run.
- FR-002: If Docker Desktop is installed but its daemon is stopped on Windows, start Docker Desktop and wait for the daemon.
- FR-003: Report actionable startup errors when Docker is unavailable, the daemon does not become ready, or SQL Server fails its health check.
- FR-004: Do not start Docker or Compose services in Testing or Production environments, and do not start the Dashboard container as part of local F5 startup.

## Acceptance Criteria

- AC-001: Given the Dashboard is launched in Development and Docker is stopped, when startup runs, then Docker Desktop is started, Compose starts only `sqlserver`, and the application continues after the service is healthy.
- AC-002: Given Docker and SQL Server are already healthy, when the Dashboard starts, then startup reuses the service and continues without creating another database container.
- AC-003: Given Docker is not installed or Docker Desktop cannot become ready, when the Dashboard starts in Development, then startup fails with an actionable diagnostic.
- AC-004: Given Testing or Production environment, when the Dashboard starts, then this development bootstrap does not run.

## Verification

- Manual: Stop Docker Desktop, launch the Dashboard with the Visual Studio Development profile, and verify Docker Desktop and the SQL Server service start before the Dashboard opens.
- Automated: Build the Dashboard project; verify Testing and Production startup remain outside the Development-only bootstrap branch.
