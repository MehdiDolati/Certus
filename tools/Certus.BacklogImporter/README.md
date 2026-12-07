# Certus Backlog Importer

The standalone backlog importer validates `docs/backlog/certus-backlog.yaml`, previews
GitHub operations without mutation, and applies the approved backlog only after an
interactive `yes` confirmation.

## Usage

```bash
dotnet run --project tools/Certus.BacklogImporter -- preview
dotnet run --project tools/Certus.BacklogImporter -- apply
```

Optional arguments:

```text
--backlog <path>
--repository <owner/repository>
--project <name>
```

## Authentication and permissions

- Authenticate with `gh auth login` for `github.com`.
- Repository Issues write permission is required for Issue creation, body updates,
  native Issue Type updates, and native Issue Field values.
- Projects read/write permission is required for Project membership and Status.
- Fine-grained tokens require `Issue Fields: read` to list owner-native Issue Fields
  and `Projects: read/write` for Project operations.

Preview never creates, updates, adds, or deletes GitHub resources and never writes
the YAML file. Apply rejects EOF or any answer other than `yes`.
