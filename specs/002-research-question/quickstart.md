# Quickstart: Create and View a Research Question

## Prerequisites

- .NET 10 SDK.
- A configured SQL Server connection for `Certus.Dashboard` using the existing `ConnectionStrings:DefaultConnection` setting.
- The EF migration for the Research question table applied by the existing startup migration path.

## Migration Smoke Check

The migration `20261130080853_AddResearchQuestion` is stored under `src/Certus.Infrastructure/Migrations/`. Start the Dashboard against the configured SQL Server and verify the startup migration succeeds. In the target database, confirm the migration is recorded and the table exists:

```sql
SELECT [MigrationId]
FROM [__EFMigrationsHistory]
WHERE [MigrationId] = '20261130080853_AddResearchQuestion';

SELECT [Id], [QuestionText], [CreatedAt]
FROM [ResearchQuestions];
```

The first query must return one row; the second must execute successfully. Startup migration behavior remains the existing `DatabaseInitializer.InitializeAsync` path.

## Automated Validation

Run focused tests while implementing:

```powershell
dotnet test tests/Certus.Domain.Tests/ --filter "FullyQualifiedName~ResearchQuestion"
dotnet test tests/Certus.Application.Tests/ --filter "FullyQualifiedName~ResearchQuestion"
dotnet test tests/Certus.Infrastructure.Tests/ --filter "FullyQualifiedName~ResearchQuestion"
dotnet test tests/Certus.IntegrationTests/ --filter "FullyQualifiedName~ResearchQuestion"
dotnet test tests/Certus.ComponentTests/ --filter "FullyQualifiedName~ResearchQuestion"
dotnet test tests/Certus.ArchitectureTests/ --filter "FullyQualifiedName~Research"
```

Before merge, run the required CI sequence:

```powershell
dotnet test tests/Certus.Domain.Tests/
dotnet test tests/Certus.Application.Tests/
dotnet test tests/Certus.Infrastructure.Tests/
dotnet test tests/Certus.IntegrationTests/
dotnet test tests/Certus.ArchitectureTests/
```

Expected result: each required project passes; focused component tests also pass for the create, empty, detail, ordering, and failure states.

## Manual End-to-End Check

1. Start the Dashboard:

   ```powershell
   dotnet run --project src/Certus.Dashboard/
   ```

2. Open `/research/questions`.
3. Submit an empty or whitespace-only value. Verify inline validation appears and no question is created.
4. Submit a valid multiline question containing leading/trailing whitespace and non-ASCII text. Verify success is shown and the saved text is not trimmed or altered.
5. Create a second question. Verify it appears above the older question.
6. Open each question. Verify the complete text and creation date are shown.
7. Restart the Dashboard and verify both records remain available.
8. Use the automated failure-path tests to verify that save/retrieval failures are visible, logged, and never presented as success or as an empty successful result.

## Expected Routes

- Question list/create: `/research/questions`
- Individual question: `/research/questions/{id}`
