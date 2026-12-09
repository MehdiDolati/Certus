# Feature Specification: Manual Research Questions

**Feature Branch**: `005-manual-research-questions`

**Created**: 2026-12-08

**Status**: Draft

**Input**: User description: "Create, list, retrieve, and view an already formulated research question without AI or external providers."

**Backlog item**: [E1.1 — Direct research-question entry (#53)](https://github.com/MehdiDolati/Certus/issues/53)

This specification defines the Release 1 acceptance scope for the direct workflow. It uses the same records and rules as the [existing Research Question specification](../002-research-question/spec.md); it does not introduce a second workflow or a separate collection.

## Clarifications

### Session 2026-12-08

- Q: What should happen to the researcher’s entered text when Certus reports that their question was not saved? → A: Keep the exact text in the open form and allow a manual retry. Do not retry automatically.
- Q: How should Certus handle saving a new question while the saved-question list is still loading when the page opens? → A: Keep the form editable, but disable Save and explain that the list is loading. Once the list loads or reports an error, allow a manual save. Do not save automatically.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Save an Already Formulated Question (Priority: P1)

As a researcher who has already formulated a question, I want to save my wording directly so I can keep it in Certus without needing help to write or refine it.

**Why this priority**: Direct entry is the shortest path from a question the researcher already has to a lasting record.

**Independent Test**: Submit a question through the direct entry flow with no providers configured and verify that one record is saved with the original text.

**Acceptance Scenarios**:

1. **AC-001 (FR-001, FR-002)**: **Given** a researcher has a formulated question containing non-ASCII characters, line breaks, and leading or trailing whitespace, **when** they submit it, **then** Certus confirms the save and records the exact submitted text with a unique reference and a creation time in UTC.
2. **AC-002 (FR-003)**: **Given** the question is empty or consists only of whitespace, **when** the researcher submits it, **then** Certus explains that question text is required and saves no record.
3. **AC-003 (FR-008)**: **Given** a valid question cannot be saved, **when** the researcher submits it, **then** Certus explains that it was not saved without confirming success, keeps the exact entered text in the open form, and lets the researcher retry manually without retrying automatically.
4. **AC-004 (FR-007)**: **Given** Certus is otherwise available, **when** a researcher creates, lists, retrieves, and opens a valid question, first with no providers configured and then with configured providers unreachable, **then** all four actions succeed in each case without calling a provider or sending question text to one.

---

### User Story 2 - Browse Saved Questions (Priority: P2)

As a researcher, I want to see which questions have already been recorded so I can find an entry to revisit.

**Why this priority**: Researchers can find saved work without remembering a question's reference.

**Independent Test**: Open the list with known records and again with none; verify that it shows the saved entries or a clear empty state, respectively.

**Acceptance Scenarios**:

1. **AC-005 (FR-001, FR-002, FR-004, FR-006)**: **Given** a researcher saves a question in the current session and there is already an older record with the same text, **when** they open the list in that session, **then** both questions appear as separate selectable entries with distinct references, the newer one first, and neither record is changed.
   - **Initial list load**: **Given** the saved-question list is still loading when the page opens, **when** the researcher enters or edits a question, **then** the form remains editable, **Save** is disabled, and Certus explains that the list is loading. Whether the list loads or reports an error, **Save** becomes available again under normal submission rules; no save is queued or submitted automatically.
2. **AC-006 (FR-004)**: **Given** there are no saved research questions, **when** the researcher opens the list, **then** Certus indicates that none have been recorded and tells the researcher how to start.

---

### User Story 3 - Retrieve and Read a Saved Question (Priority: P3)

As a researcher, I want to open one saved question from the list or by its stable reference so I can read the full wording without changing the record.

**Why this priority**: A researcher needs to be able to return to the exact recorded question, even after leaving the application.

**Independent Test**: Start with a known saved record and its reference. Open it from the list and by reference, then try a reference that has no matching record.

**Acceptance Scenarios**:

1. **AC-007 (FR-002, FR-004, FR-005, FR-006)**: **Given** a recorded question and its reference, **when** the researcher restarts the application and opens the question from the list or directly by reference, **then** Certus returns that same record and shows the full saved wording and creation date without changing the record.
2. **AC-008 (FR-005)**: **Given** a question reference has no matching record, **when** the researcher tries to open it, **then** Certus indicates the question was not found and does not show another record in its place.
3. **AC-009 (FR-008)**: **Given** saved questions exist but cannot be loaded, **when** the researcher opens the list or tries to open a known question, **then** Certus says it could not load the requested information rather than reporting that no questions exist or that the question was not found.

### Edge Cases

- Empty and whitespace-only input is not a question. For valid input, whitespace, line breaks, and non-ASCII text are part of the submitted wording and are preserved.
- Identical text is allowed in separate records; a question is retrieved by reference, not by matching its wording.
- An empty list, a missing record, and a failed load have distinct outcomes. A failed save leaves the entered text in the open form for a manual retry.
- The initial list load blocks saving, not editing the draft. An initial list load error does not keep the form from accepting a later manual save.
- An absent or unreachable provider does not change the manual workflow.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: Certus MUST let a researcher save an already formulated question by entering a single plain-text statement. No other user-entered field or approval step is required. This slice sets no product-level length cap. While the initial saved-question list is loading on page open, Certus MUST keep the form editable, disable **Save**, and explain that the list is loading. When the list loads or reports an error, Certus MUST lift the temporary restriction. Certus MUST NOT queue a save or start one automatically when loading finishes.
- **FR-002**: Certus MUST preserve the submitted text verbatim, assign each saved question a unique, stable reference, and record its creation time in UTC. A saved question MUST remain available after the application restarts. Certus MUST NOT merge records based on identical text.
- **FR-003**: Certus MUST reject submissions with no non-whitespace character, explain what is missing, and create no record for the rejected submission.
- **FR-004**: Certus MUST list saved research questions newest first as individually selectable entries and include a successfully saved entry when the list is opened in the same session. If the list is empty, it MUST explain that no questions are recorded and how to begin.
- **FR-005**: Certus MUST retrieve the specific saved question identified by its stable reference and indicate when no record matches that reference.
- **FR-006**: Certus MUST show the full saved question text and creation date when the researcher opens its entry or reference. Listing, retrieving, and viewing MUST NOT alter the stored question.
- **FR-007**: Creating, listing, retrieving, and viewing MUST work without AI or any external provider configured or available. The direct workflow MUST NOT invoke an external provider or send it any question text.
- **FR-008**: Certus MUST tell the researcher when it cannot save a question or load the list or an individual question. After a failed save, Certus MUST keep the exact entered text in the open form, allow a manual retry, and MUST NOT retry automatically or report success. A failed load MUST NOT be reported as an empty list or missing question.

### Key Entities *(include if feature involves data)*

- **Research Question**: A researcher-authored statement that identifies something to investigate. It consists of the exact saved text, a stable reference unique to that record, and the date and time of creation in UTC. This slice adds no author, provenance, or lifecycle fields.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: Every valid save in acceptance testing appears in the newest-first list on the next visit to the list in the same application session and can be reopened by the same reference after a restart. In initial list load tests, the form remains editable with a loading explanation and **Save** unavailable. For both successful and failed list loads, manual saving becomes available again and there are zero queued or automatic saves.
- **SC-002**: Every tested entry opens the intended record and displays its complete original wording and creation date, including when the wording spans multiple lines or is shared by two distinct records.
- **SC-003**: All four actions succeed with no providers configured and with providers unavailable; the direct workflow makes zero external provider calls in both cases.
- **SC-004**: Every tested blank submission, unknown reference, and failed save or load gives the researcher an explanation that matches what happened. Blank submissions create zero records, unknown references display zero substitute records, and failed operations are never reported as success or absence. Every tested failed save leaves the exact entered text in the open form for a manual retry and results in zero automatic retries.

## Assumptions

- The initial user is a solo researcher who arrives with a formulated question. Creating a record does not judge the question's merit or start research, enrichment, or analysis.
- The existing Research-owned question collection and normal Certus access and storage are available. The manual path does not require any separate provider account or configuration.
- Review, editing, and status control belong to E1.2. AI-assisted formulation and refinement belong to E1.3. Neither is part of direct entry or readback, and deleting or archiving questions is also out of scope.
- The [Release 1 localization baseline](../../docs/product/release-1-scope.md#53-mandatory-from-the-beginning-localization-ready-architecture) still applies: presentation can support Persian and English and either text direction without changing stored questions. Full translations are not part of this slice.
- The goal is to verify the existing direct workflow against E1.1; no new latency or scale target is introduced.

## Test Mapping

These methods establish the baseline in [quickstart.md](./quickstart.md#1-run-the-baseline). Planned checks are not results. New regressions must be mapped by method and approved before any production change.

| Acceptance Criteria | Test File | Test Method | Remaining verification |
|---|---|---|---|
| AC-001 | [ResearchQuestionTests.cs](../../tests/Certus.Domain.Tests/Research/ResearchQuestionTests.cs), [ResearchQuestionIntegrationTests.cs](../../tests/Certus.IntegrationTests/Research/ResearchQuestionIntegrationTests.cs) | `ResearchQuestion_ValidText_Should_PreserveExactText`, `ResearchQuestion_Creation_Should_AssignUniqueIdentityAndUtcTimestamp`, `ResearchQuestionIntegration_FreshScope_Should_PreserveSavedQuestion` | T007: interactive save and exact detail readback. |
| AC-002 | [ResearchQuestionServiceTests.cs](../../tests/Certus.Application.Tests/Research/ResearchQuestionServiceTests.cs), [ResearchQuestionCreateTests.cs](../../tests/Certus.ComponentTests/Research/ResearchQuestionCreateTests.cs) | `CreateAsync_WhitespaceText_Should_ThrowWithoutPersisting`, `ResearchQuestionCreate_EmptyOrWhitespace_Should_RequireQuestion` | T007: verify no saved rows after empty or whitespace input in the real page. |
| AC-003 | [ResearchQuestionServiceTests.cs](../../tests/Certus.Application.Tests/Research/ResearchQuestionServiceTests.cs), [ResearchQuestionCreateTests.cs](../../tests/Certus.ComponentTests/Research/ResearchQuestionCreateTests.cs) | `CreateAsync_SaveFailure_Should_PropagateWithoutReturningSuccess`, `ResearchQuestionCreate_SaveFailure_Should_ShowFailureWithoutSuccess` | T007: pre-commit failure, retained draft, no background retry, and exactly one row on explicit retry. |
| AC-004 | No existing qualifying test | — | T008: exercise all four actions and observe every provider boundary in both modes. |
| AC-005 | [ResearchQuestionRepositoryTests.cs](../../tests/Certus.Infrastructure.Tests/Persistence/Research/ResearchQuestionRepositoryTests.cs), [ResearchQuestionIntegrationTests.cs](../../tests/Certus.IntegrationTests/Research/ResearchQuestionIntegrationTests.cs) | `ResearchQuestionRepository_GetAll_Should_OrderNewestFirstAndAllowDuplicates`, `ResearchQuestionIntegration_DuplicateText_Should_HaveSeparateIdentitiesAndNewestFirst` | T011–T012: detached row comparison, browser list and distinct links, and pending-load success and failure cases. |
| AC-006 | [ResearchQuestionListTests.cs](../../tests/Certus.ComponentTests/Research/ResearchQuestionListTests.cs) | `ResearchQuestionList_NoSavedQuestions_Should_ShowEmptyState` | T012: empty guidance on the real page. |
| AC-007 | [ResearchQuestionIntegrationTests.cs](../../tests/Certus.IntegrationTests/Research/ResearchQuestionIntegrationTests.cs), [ResearchQuestionDetailTests.cs](../../tests/Certus.ComponentTests/Research/ResearchQuestionDetailTests.cs) | `ResearchQuestionIntegration_HostRestart_Should_PreserveSavedQuestion`, `ResearchQuestionDetail_SavedQuestion_Should_ShowTextAndCreationDate` | T016: exact readback in the browser. T017: [separate SQL Server process-restart check](./quickstart.md#2-exercise-the-dashboard-with-no-providers-configured); the in-memory test is not a substitute. |
| AC-008 | [ResearchQuestionServiceTests.cs](../../tests/Certus.Application.Tests/Research/ResearchQuestionServiceTests.cs), [ResearchQuestionDetailTests.cs](../../tests/Certus.ComponentTests/Research/ResearchQuestionDetailTests.cs) | `GetByIdAsync_MissingQuestion_Should_ReturnNull`, `ResearchQuestionDetail_QuestionDoesNotExist_Should_ShowNotFound` | T016: an unknown reference after displaying a known record, without showing substitute content. |
| AC-009 | [ResearchQuestionRepositoryTests.cs](../../tests/Certus.Infrastructure.Tests/Persistence/Research/ResearchQuestionRepositoryTests.cs), [ResearchQuestionListTests.cs](../../tests/Certus.ComponentTests/Research/ResearchQuestionListTests.cs), [ResearchQuestionDetailTests.cs](../../tests/Certus.ComponentTests/Research/ResearchQuestionDetailTests.cs) | `ResearchQuestionRepository_RetrievalFailure_Should_WrapDatabaseException`, `ResearchQuestionRepository_GetByIdFailure_Should_WrapDatabaseException`, `ResearchQuestionList_RetrievalFailure_Should_ShowFailureNotEmptySuccess`, `ResearchQuestionDetail_RetrievalFailure_Should_ShowFailure` | T012/T016: post-commit refresh error, failure after a known detail, and a late response on a different active reference. |

### Added checks for test review

| Acceptance Criteria | Test File | Test Method |
|---|---|---|
| AC-001–AC-003 | [ManualResearchQuestionCreateTests.cs](../../tests/Certus.E2ETests/Research/ManualResearchQuestionCreateTests.cs) | `Create_ValidDraft_Should_PersistExactTextAndShowDetail`, `Create_BlankDraft_Should_ShowValidationWithoutSaving`, `Create_PreCommitFailure_Should_KeepDraftAndSaveOnlyOnManualRetry` |
| AC-004 | [ManualResearchQuestionProviderIndependenceTests.cs](../../tests/Certus.E2ETests/Research/ManualResearchQuestionProviderIndependenceTests.cs) | `ManualWorkflow_WithoutAnAvailableProvider_Should_SaveListAndReadWithoutInvocations` (both provider modes) |
| AC-005, AC-006, AC-009 | [ManualResearchQuestionListTests.cs](../../tests/Certus.E2ETests/Research/ManualResearchQuestionListTests.cs) | `List_InitialReadPending_Should_BlockSaveWithoutBlockingDraft`, `List_DuplicateWording_Should_ShowSeparateLinksNewestFirst`, `List_EmptyStore_Should_ShowHowToStart`, `List_RefreshFailsAfterCommit_Should_ShowBothOutcomes` |
| AC-007–AC-009 | [ManualResearchQuestionDetailTests.cs](../../tests/Certus.E2ETests/Research/ManualResearchQuestionDetailTests.cs) | `Detail_KnownThenUnknownReference_Should_ShowExactRecordThenNotFound`, `Detail_LoadFailureAfterKnownRecord_Should_NotShowMissingOrStaleDetail`, `Detail_EarlierResponseCompletesLast_Should_NotReplaceActiveDetail` |
| AC-007 | [SqlServerResearchQuestionRestartTests.cs](../../tests/Certus.E2ETests/Research/SqlServerResearchQuestionRestartTests.cs) | `Workflow_SqlServerBackedDashboardRestarts_Should_ReopenBothOriginalRecordsWithoutWrites` (separate, opt-in SQL Server run) |
| AC-008 | [ResearchQuestionRepositoryTests.cs](../../tests/Certus.Infrastructure.Tests/Persistence/Research/ResearchQuestionRepositoryTests.cs) | `ResearchQuestionRepository_GetByIdUnknown_Should_NotSubstituteSavedQuestion` |
| Release 1 direction readiness | [ManualResearchQuestionPresentationTests.cs](../../tests/Certus.E2ETests/Research/ManualResearchQuestionPresentationTests.cs) | `Workflow_LayoutDirection_Should_KeepControlsFeedbackAndExactDetailUsable` (LTR and RTL) |

The mapped regression tests were approved on 2026-12-08 as the basis for the three targeted fixes. The [browser results](./quickstart.md#3-verify-degraded-cases-and-presentation) record five reproduced failures before the fixes and 17 passing cases afterward. The [separate SQL Server restart check](./quickstart.md#2-exercise-the-dashboard-with-no-providers-configured) passed both saved-list clicks, both original URLs, and the unchanged-row comparison.
