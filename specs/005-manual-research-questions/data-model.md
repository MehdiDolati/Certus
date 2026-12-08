# Data Model: Manual Research Questions

**Feature**: [E1.1](./spec.md) | **Baseline**: [Research Question model](../002-research-question/data-model.md)

## ResearchQuestion

The Research bounded context owns the existing `ResearchQuestion` aggregate. This slice adds no fields, relationships, or statuses. The Dashboard uses the Application read model rather than an EF entity.

| Attribute | Domain and read model | SQL Server | Rules |
|---|---|---|---|
| `Id` | `Guid` | `uniqueidentifier`, primary key | Assigned when the aggregate is created. Stable across reads and restarts. Every saved record has its own ID, including records with identical text. |
| `QuestionText` | `string` | Required `nvarchar(max)` | The only researcher-supplied value. The submitted plain text must contain a non-whitespace character. Preserve the value exactly, including whitespace, line breaks, Unicode, and case. No product-level length cap or uniqueness rule on text. |
| `CreatedAt` | UTC `DateTime` | Required `datetime2` | Set at creation, not on read. SQL Server stores the timestamp value; the existing EF converter restores the UTC kind when it materializes the record. Date display may be formatted for presentation without rewriting the value. |

## Lifecycle and queries

- **Open form**: The draft is transient form state, not a saved research record. It remains editable during the initial list load and stays intact after a failed save for manual retry. Neither event persists a separate draft or queues a save.
- **Create**: Construct the aggregate only from valid text, add it to the existing repository, and commit it before reporting success. Invalid input does not create a record. A storage failure is not a successful save.
- **List**: Read the saved rows newest first by `CreatedAt`, with one entry per ID. This slice does not specify tie ordering. A successful query with no rows returns an empty list, not a failure.
- **Retrieve and view**: Look up the exact ID and show that record, or return not found if no row matches. A storage error remains distinct from a missing record. Reads do not modify the text, creation time, or identity.
- **Restart**: The same configured database retains the record and its ID. The model has no edit, lifecycle transition, archive, or delete operation in E1.1.

## Persistence and boundaries

Reuse the [existing EF mapping](../../src/Certus.Infrastructure/Persistence/Configurations/ResearchQuestionConfiguration.cs) and `20261130080853_AddResearchQuestion` migration. Application returns `ResearchQuestionDto` with these same three fields. No author, provenance, provider, market instrument, language, or layout direction is required. Any assisted refinement that refers to an existing question belongs to E1.3 and does not change this record or schema.
