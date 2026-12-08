# Dashboard Contract: Manual Research Questions

[Specification](../spec.md) · [Data model](../data-model.md)

These are existing Dashboard routes, not a new HTTP API. The direct pages use the Application `IResearchQuestionService` for storage operations.

| User action | Existing entry point | Required result |
|---|---|---|
| Create | **Research** navigation or `/research/questions`, using the plain-text question form | One valid submission saves one record with a new stable reference. Confirm only after persistence succeeds. Blank or whitespace-only input shows validation and saves nothing. A storage failure shows a save error, not a save confirmation. |
| List | `/research/questions` | Show the records newest first, including a newly saved record on the next list load in the same session. Identical text may appear as separate entries; each entry links to its own reference. For a successful empty result, explain how to begin. If the list fails to load, show a load error, not an empty list. |
| Retrieve | Select a list entry or open `/research/questions/{id}` with the saved GUID | Look up only that ID. An unknown ID gets a not-found state; a storage failure gets a load-error state. Neither may display a different record or stale detail as the result. |
| View | Successful retrieval on `/research/questions/{id}` | Show the full plain-text value with original line breaks and spacing and its recorded creation date. Viewing does not mutate the record. The same direct link and list entry work after restarting the Dashboard with the same database. |

## Presentation and boundaries

- Preserve meaningful whitespace and Unicode in the submitted data and detail rendering. Layout direction and date formatting may change presentation, not the saved text, reference, or timestamp.
- Loading or saving is not the same as an empty or missing result. If persistence succeeds but refreshing the list fails, the save confirmation and the list failure describe two separate outcomes.
- None of the direct actions invokes AI or another external provider, forwards question text to one, or depends on a provider account. Normal Certus storage remains a dependency. The separate optional refinement action is not part of this contract.
- The current implementation points are the [create/list page](../../../src/Certus.Dashboard/Components/Pages/ResearchQuestions.razor) and [detail page](../../../src/Certus.Dashboard/Components/Pages/ResearchQuestionDetail.razor). Do not add fields, change routes, or expose a new endpoint to satisfy this contract.
