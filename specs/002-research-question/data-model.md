# Data Model: Research Question

## Aggregate: `ResearchQuestion`

**Bounded context**: Research
**Aggregate root**: Yes
**Lifecycle**: Created once; editing, deletion, and archiving are outside this feature.

| Field | Type | Required | Rules |
|---|---|---:|---|
| `Id` | `Guid` | Yes | Stable, non-empty identity unique to this record; duplicate question text is permitted. |
| `QuestionText` | `string` | Yes | Must contain at least one non-whitespace character. Preserve the submitted string exactly, including leading/trailing whitespace, line breaks, and Unicode. No product-level maximum length is specified. |
| `CreatedAt` | `DateTime` (UTC) | Yes | Set at creation and immutable; shown as the question's creation date. |

## Invariants

1. A question cannot be created when its text is null, empty, or whitespace-only.
2. Validation MUST NOT trim or otherwise normalize valid submitted text.
3. Each creation produces an independently addressable record, even when another question has identical text.
4. The aggregate has no hypothesis, status, author account, dataset, strategy, or external-provider relationship in this feature.
5. The list is ordered by descending `CreatedAt` (newest first).
6. A failed persistence operation does not produce a success result or success confirmation.

## Persistence Mapping

- Map `ResearchQuestion` to its own table through the existing `CertusDbContext`.
- Map `Id` as the primary key and `QuestionText`/`CreatedAt` as required columns.
- Preserve Unicode and avoid truncation; use the provider's unbounded text mapping because the spec defines no maximum.
- Do not add a unique index on `QuestionText`.
- Generate and commit the normal EF Core migration and model snapshot under `src/Certus.Infrastructure/Migrations/` for the existing SQL Server database.
- Keep integration tests on the existing shared SQLite in-memory connection and verify create/read round trips, including exact text preservation.

## Queries

- `GetAllAsync`: return all saved questions ordered newest-first.
- `GetByIdAsync(Guid id)`: return the matching question or not-found.
- `AddAsync(ResearchQuestion question)` and persistence save: write one record; wrap recognized storage failures in the application-level persistence exception and let unexpected failures propagate.

No cross-context relationships or domain events are required for this feature.
