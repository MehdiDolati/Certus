# Feature Specification: Create and View a Research Question

**Feature Branch**: `002-research-question`

**Created**: 2026-11-29

**Status**: Draft

**Input**: Create and view a research question as the first user-facing feature in Epic E1 of `docs/product/epic-roadmap.md`.

## Clarifications

### Session 2026-11-29

- Q: Should a research question be captured as one required question statement, or as a separate title plus question text? → A: One required question statement.
- Q: Which domain context should own research-question behavior? → A: Create a dedicated Research context and amend the constitution and architecture docs.
- Q: Should valid question text be trimmed, and what is the default list order? → A: Preserve submitted text exactly, including leading and trailing whitespace; list newest questions first.
- Q: Must the broader roadmap/MVP document conflict be resolved before planning this feature? → A: Plan this feature against its clarified spec and roadmap scope; defer global product-document reconciliation.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Create a Research Question (Priority: P1)

As a solo researcher, I want to record a research question so that I can preserve what I intend to investigate and return to it later.

**Why this priority**: A research question is the smallest durable artifact that starts the research workflow. The feature must provide value without requiring hypotheses, datasets, or external tools.

**Independent Test**: Submit a non-empty research question and confirm that Certus confirms creation and the question is available to view.

**Acceptance Scenarios**:

1. **Given** the research-question creation form, **When** the researcher submits a question containing non-whitespace text, **Then** Certus saves it as a distinct research record and confirms success.
2. **Given** the creation form, **When** the researcher submits an empty or whitespace-only question, **Then** Certus explains that a question is required and does not create a record.
3. **Given** a valid submission, **When** persistence fails, **Then** Certus reports that the question was not saved and does not show a success confirmation.
4. **Given** a valid question with leading or trailing whitespace, **When** it is saved and viewed, **Then** the submitted text is preserved exactly.

### User Story 2 - Find and View a Saved Research Question (Priority: P2)

As a solo researcher, I want to see my saved research questions and open one so that I can recall its exact wording.

**Why this priority**: A saved question is only useful as a research artifact if the researcher can retrieve it after creation and in a later visit.

**Independent Test**: With a previously saved research question available, open the research-question list and view the full text and creation date.

**Acceptance Scenarios**:

1. **Given** one or more saved research questions, **When** the researcher opens the research-question list, **Then** Certus displays each question in a readable form.
2. **Given** a question in the list, **When** the researcher opens it, **Then** Certus displays its complete text and creation date.
3. **Given** a saved question, **When** the application is restarted and the researcher returns to the list, **Then** that question remains available.
4. **Given** no saved questions, **When** the researcher opens the list, **Then** Certus displays an empty state that explains there are no questions yet.
5. **Given** questions created at different times, **When** the researcher opens the list, **Then** the newest question appears first.
6. **Given** a saved question containing line breaks or non-ASCII characters, **When** the researcher opens it, **Then** its complete text remains intact and readable.

### Edge Cases

- Empty text, whitespace-only text, and text with leading or trailing whitespace.
- A persistence failure during creation or retrieval.
- Multiple questions with identical wording; each saved record remains independently addressable.
- Question text containing line breaks or non-ASCII characters must remain readable and intact.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: Certus MUST allow the researcher to submit a research question as plain text.
- **FR-002**: The question MUST contain at least one non-whitespace character. An invalid submission MUST NOT create a record.
- **FR-003**: Each saved question MUST have a stable identity and a creation timestamp.
- **FR-004**: Certus MUST provide a list of saved research questions and a way to open an individual question.
- **FR-005**: The individual question view MUST show the complete question text and its creation date.
- **FR-006**: Saved questions MUST remain available after the application is restarted.
- **FR-007**: Certus MUST display a clear empty state when no questions have been saved.
- **FR-008**: If a save or retrieval operation fails, Certus MUST communicate the failure and MUST NOT present an unsuccessful save as successful.
- **FR-009**: Questions with identical text MUST be permitted as separate records with separate identities.
- **FR-010**: Certus MUST preserve the exact submitted text of a valid question, including leading and trailing whitespace.
- **FR-011**: The saved-question list MUST display questions in newest-first order.

### Key Entities

- **Research Question**: A human-authored, plain-text question that identifies something the researcher intends to investigate. It has a stable identity and creation timestamp. This feature does not treat the question as a hypothesis, conclusion, or strategy.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: A researcher can submit a valid question and then see it in the saved-question list during the same application session.
- **SC-002**: A researcher can open a saved question and see its complete text and creation date.
- **SC-003**: A saved question remains retrievable after an application restart.
- **SC-004**: Empty and whitespace-only submissions produce a validation message and create no saved question.
- **SC-005**: When no questions exist, the list communicates the empty state and how to begin.

## Assumptions

- The initial user is a solo researcher using a local/single Certus deployment; user accounts and multi-user permissions are not required for this feature.
- A research question is entered as one required plain-text statement. A separate title, project hierarchy, status, attachments, and rich-text formatting are not required in this feature. Valid question text is preserved exactly as submitted.
- The initial research scope is Forex, but this feature does not validate instrument names or require a market-data connection.
- The question is created by a human and remains within the configured Certus deployment. This feature does not send question text to an AI provider or other external service.
- Editing, deleting, and archiving a question are deferred to separate feature decisions.
- Research-question behavior belongs to a dedicated Research bounded context, as approved for Epic E0 and recorded in the architecture guidance. It is initially a logical module in the existing Domain project, not a separately deployed service.

## Scope Boundaries

This feature covers creation, listing, and viewing of human-authored research questions only.

It does not include:

- Research projects, observations, hypotheses, or decisions.
- Dataset registration, provider ingestion, or data validation.
- Experiment planning, result entry, or backtesting.
- Strategy candidates, lifecycle promotion, deployment, or trading operations.
- AI-generated content, AI analysis, or external integrations.
- Persian translations or a complete RTL experience.

## Epic Traceability

- **Epic**: E1 — Provide a dependable solo research workspace.
- **Roadmap priority**: First useful release.
- **Roadmap source**: [Epic Roadmap](../../docs/product/epic-roadmap.md#e1--provide-a-dependable-solo-research-workspace).
- **Feature slice**: Create and view a research question.
- **Prerequisite**: E0's Research-context ownership decision is resolved; broader product-roadmap alignment remains a separate concern.

## Certus Delivery Constraints

- Acceptance scenarios MUST have corresponding automated tests written before implementation, in accordance with the Certus Constitution.
- The implementation plan MUST preserve the repository's clean-architecture and bounded-context dependency rules.
- This specification is a product contract; storage technology, exact file placement within the Research context, and UI composition are for the planning phase to determine.

## Test Mapping

| Acceptance Criterion | Test File | Test Method |
|---|---|---|
| US1/AC-001 | `tests/Certus.ComponentTests/Research/ResearchQuestionCreateTests.cs` | `ResearchQuestionCreate_ValidQuestion_Should_ShowSuccessAndSavedRecord` |
| US1/AC-002 | `tests/Certus.ComponentTests/Research/ResearchQuestionCreateTests.cs` | `ResearchQuestionCreate_EmptyOrWhitespace_Should_RequireQuestion` |
| US1/AC-003 | `tests/Certus.ComponentTests/Research/ResearchQuestionCreateTests.cs` | `ResearchQuestionCreate_SaveFailure_Should_ShowFailureWithoutSuccess` |
| US1/AC-004 | `tests/Certus.ComponentTests/Research/ResearchQuestionCreateTests.cs` | `ResearchQuestionCreate_PreservedWhitespace_Should_RemainExact` |
| US2/AC-001 | `tests/Certus.ComponentTests/Research/ResearchQuestionListTests.cs` | `ResearchQuestionList_WithSavedQuestions_Should_ShowReadableItems` |
| US2/AC-002 | `tests/Certus.ComponentTests/Research/ResearchQuestionDetailTests.cs` | `ResearchQuestionDetail_SavedQuestion_Should_ShowTextAndCreationDate` |
| US2/AC-003 | `tests/Certus.IntegrationTests/Research/ResearchQuestionIntegrationTests.cs` | `ResearchQuestionIntegration_HostRestart_Should_PreserveSavedQuestion` |
| US2/AC-004 | `tests/Certus.ComponentTests/Research/ResearchQuestionListTests.cs` | `ResearchQuestionList_NoSavedQuestions_Should_ShowEmptyState` |
| US2/AC-005 | `tests/Certus.ComponentTests/Research/ResearchQuestionListTests.cs` | `ResearchQuestionList_NewestFirst_Should_OrderByCreationTime` |
| US2/AC-006 | `tests/Certus.ComponentTests/Research/ResearchQuestionDetailTests.cs` | `ResearchQuestionDetail_LineBreaksAndUnicode_Should_RemainIntact` |
