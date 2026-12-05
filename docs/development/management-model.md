# Certus Project Management Model

**Status:** Accepted — Initial Design  
**Version:** 1.1
**Last Updated:** 2026-12-05
**Scope:** Product and project management workflow for Certus  
**Implementation Status:** Initial work-item model and GitHub templates/configuration are documented; backlog automation and agent orchestration are deferred

---

## 1. Purpose

This document defines the initial approach for managing Certus as a software product.

The goal is to use GitHub as the central workspace for product planning, work tracking, and engineering delivery, while keeping technical specifications and implementation artifacts in the source repository.

The primary objectives are:

- Keep product and engineering work visible in one place.
- Maintain project context alongside the source code.
- Make it easy to resume work after interruptions.
- Separate product planning from technical implementation details.
- Maintain traceability between product requirements and engineering work.
- Avoid unnecessary tools, processes, and automation.

**Guiding principle:** Start with existing GitHub capabilities. Introduce additional tooling, processes, or automation only when a demonstrated need justifies it.

## 2. Tool Responsibilities

Each tool has a distinct responsibility.

| Tool | Responsibility |
|---|---|
| GitHub Projects | Product backlog, prioritization, planning, roadmap, and work visibility |
| GitHub Issues | Trackable work items and their lifecycle |
| Spec-Kit | Feature specifications, implementation plans, and engineering tasks |
| Git Repository | Source of truth for code, documentation, and technical decisions |

For Certus planning, GitHub is the source of truth for the product backlog.
The maintained backlog structure is Epic → Feature. Tasks are generated and
managed through Spec Kit after a Feature is selected; they are not normally
created in advance in the product backlog.

### 2.1 Relationship Between GitHub Issues and Spec-Kit

GitHub Issues and Spec-Kit serve different purposes.

- GitHub Issues represent work that needs independent management or tracking.
- Spec-Kit describes and structures the engineering work required to implement a Feature.
- Spec-Kit tasks do not automatically become GitHub Issues.
- Only tasks that require independent tracking, assignment, prioritization, or visibility should be promoted to GitHub Issues.
- Feature Issues should reference their related Spec-Kit artifacts when applicable.

The objective is to avoid duplicating the same information in multiple places.

### 2.2 Agent Execution

Agent execution monitoring is separate from Work Item management.

A Work Item describes what needs to be accomplished and its lifecycle. Agent execution state describes what an Agent is currently doing.

These concepts must not be mixed.

Possible future Agent execution states include:

- Running
- Waiting for Approval
- Failed
- Completed

The Agent execution model and its integration with GitHub Projects are deferred.

### 2.3 Manual Feature Orchestration

Feature selection and Spec Kit execution begin through an explicit human
command. The intended future workflow is:

1. A selector identifies the highest-priority eligible Feature from the GitHub
   backlog and gathers product scope, dependencies, and relevant repository
   context.
2. The selector initiates Spec Kit Specify for that Feature.
3. The workflow stops for human review and approval of `spec.md`.
4. Only after approval does it generate `plan.md`, again stopping for human
   review and approval before implementation proceeds.
5. Tasks are generated from the approved specification and plan. They provide
   execution detail and are not pre-existing product backlog items.

This is an intended future workflow. It is not currently implemented by a
backlog selector or automated orchestration system. GitHub Issue Status and
Agent execution states remain conceptually separate.

## 3. Work Item Model

The initial Work Item types are:

| Type | Definition |
|---|---|
| Epic | A significant product area or broad capability, realized through one or more Features |
| Feature | An independent, recognizable, and evaluable product capability |
| Task | An executable unit of work requiring independent tracking |
| Bug | A defect requiring investigation or correction |
| Chore | Maintenance or technical-quality work that does not directly deliver a new product capability |
| Spike | Time-boxed research or exploration intended to reduce uncertainty and produce evidence or a decision |

### GitHub Issue Types

Work Item types are implemented using GitHub's native Issue Types feature, not a custom Project field.

The six supported types are:

- Epic
- Feature
- Task
- Bug
- Chore
- Spike

The default GitHub types (Feature, Task, Bug) are retained. Epic, Chore, and Spike are added as custom Issue Types.

Each Issue Type has its own description and can have specific Issue Fields displayed through Field Visibility settings.

### 3.1 Hierarchy

The primary Work Item hierarchy is:

**Epic → Feature**

Tasks are execution-level work created by Spec Kit after a selected Feature
enters the engineering workflow. They are not normally maintained as
pre-defined product backlog items.

Rules:

- An Epic may initially contain only one Feature.
- A Feature must represent an independently recognizable and evaluable product capability.
- A Feature normally belongs to an Epic.
- Not every Spec-Kit task needs to become a GitHub Issue.
- Bug, Chore, and Spike are Work Item types, not additional hierarchy levels.
- These items may exist independently or be associated with a relevant Epic or Feature.
- No Initiative layer will be introduced initially.
- The GitHub Project itself represents the Certus product. A separate Product-level Issue is unnecessary.

An Initiative may be reconsidered if several Epics later need coordination under a broader strategic objective.

### 3.2 User Stories

User Stories are an optional way to express user needs within a Feature.

The recommended format is:

> As a [role], I want [capability], so that [benefit].

Rules:

- User Stories are not independent Work Item types.
- User Stories do not introduce an additional hierarchy level.
- They may be documented in a Feature Issue or its Spec-Kit specification.
- They are optional; technical Features may use other forms of requirements.
- Individual User Stories do not need separate GitHub Issues unless future experience demonstrates a need for independent tracking.

A separate Story level is intentionally excluded from the initial model. Introducing it would add another layer of tracking and potentially overlap with the existing Feature and Task definitions.

This decision may be revisited if Features regularly contain multiple independently deliverable user workflows that cannot be managed effectively through the current structure.

### 3.3 Feature Definition

A Feature must describe an independent product capability.

A Feature should have:

- A clear objective.
- A defined scope.
- An identifiable product or technical value.
- Observable and verifiable Acceptance Criteria.
- Relevant dependencies and constraints, when applicable.

A Feature does not necessarily require a Spec-Kit specification.

Simple Features may be sufficiently defined directly in their GitHub Issue. More complex Features should use Spec-Kit for detailed technical specification and implementation planning.

### 3.4 Chore

Chore represents maintenance and technical-quality work that does not directly introduce a new product capability.

Examples include:

- Dependency upgrades.
- CI/CD maintenance.
- Refactoring.
- Logging and observability improvements.
- Documentation maintenance.
- Development environment improvements.
- Security and technical-debt remediation.

### 3.5 Spike

A Spike is a time-boxed investigation intended to reduce uncertainty.

A Spike should define:

- A specific research question.
- Relevant context.
- Investigation scope.
- A timebox.
- Expected output.
- Decision criteria.

Possible outputs include research findings, evidence, comparisons, prototypes, recommendations, or explicit decisions.

A negative result is still a valid outcome if it reduces uncertainty and supports a decision.

A Spike should not continue indefinitely without a clear reason to extend its timebox.

## 4. Work Item Lifecycle

The shared Status field uses the following values:

| Status | Meaning |
|---|---|
| Backlog | Recorded but not selected for execution |
| Ready | Sufficiently defined and ready to be started |
| In Progress | Work has started |
| In Review | Output is awaiting review or approval |
| Done | Acceptance conditions have been met |
| Cancelled | Work is no longer planned |

### 4.1 Lifecycle Rules

- In Review is used when the nature of the work requires review; it is not mandatory for every item.
- Blocked is represented by a Label, not a Status.
- The Blocked Label preserves the item's lifecycle state.
- The reason for a blocker should be documented in the Issue.
- Status transitions are manual initially.
- Automation may be introduced later if a real operational need is demonstrated.

Not every Work Item type needs to use every Status.

For example:

- A small Chore may move directly from In Progress to Done.
- A Spike may be completed when its research outcome and decision are accepted.
- A Feature may require In Review before being marked Done.

### 4.2 Epic Status

Epic status should represent the overall progress of its underlying work rather than simply copying the status of one child item.

The exact aggregation rules may be defined later when the hierarchy and reporting needs are tested with real work items.

## 5. Priority Model

The initial Priority field uses four levels:

| Priority | Meaning |
|---|---|
| Urgent | Requires immediate attention |
| High | Important and should be prioritized |
| Medium | Normal priority |
| Low | Lower priority or deferrable |

Priority represents importance, not an unconditional execution order.

Dependencies, readiness, available capacity, and current project objectives must also be considered when selecting work.

## 6. Estimation and Planning

### 6.1 Estimate

Estimate is measured in hours.

It represents the expected active effort required to complete the work, excluding waiting time.

Examples:

- A task estimated at 3 hours may span two calendar days if it involves waiting for feedback or approval.
- Estimate is not elapsed calendar duration.
- For a Spike, Estimate represents the timebox budget rather than a guaranteed completion time.

Parent and child estimates must not be summed together when doing so would double-count the same work.

Parent-level estimates may initially be approximate and refined as work is decomposed.

### 6.2 Actual Effort

Actual Effort will not be recorded initially.

This decision may be reconsidered if actual effort data becomes useful for estimate calibration, capacity planning, or delivery forecasting.

### 6.3 Iterations

The planning iteration length is **two weeks**.

Iterations provide a planning and review window, not an unconditional delivery commitment.

At the beginning of an iteration:

1. Select sufficiently defined and prioritized work.
2. Review estimates against available capacity.
3. Assign selected items to the iteration.
4. Track progress through Work Item Status.

At the end of an iteration:

1. Review completed work.
2. Identify unfinished work.
3. Reassess priorities and dependencies.
4. Carry forward unfinished work where appropriate.

The two-week iteration is a planning convention. It does not require every item to be completed within that period.

No Velocity, Burndown, or mandatory Scrum ceremonies are required initially.

## 7. Target Dates

Target Date is used selectively.

Rules:

- Features: use when a delivery target has been planned.
- Epics: use only when a meaningful broader target exists.
- Tasks and other Work Item types: no Target Date by default.

A Target Date is a planning target, not a guarantee.

Start Date will not be introduced initially.

## 8. GitHub Project Fields

The initial Project field model is:

| Field | Type | Purpose |
|---|---|---|
| Title | Built-in | Work Item title |
| Type | Single Select | Epic, Feature, Task, Bug, Chore, Spike |
| Status | Single Select | Shared lifecycle |
| Priority | Single Select | P0–P3 |
| Assignees | Built-in | Human or Agent responsibility |
| Parent issue | Built-in | Hierarchical relationship |
| Labels | Built-in | Blocked and other classifications |
| Estimate | Number | Estimated active effort in hours |
| Iteration | Built-in | Two-week planning period |
| Target Date | Date | Selective delivery target |

### Project Fields

GitHub Project fields are reserved for project-specific planning and execution management.

| Field | Type | Purpose |
|---|---|---|
| Status | Single select (built-in) | Work Item lifecycle |
| Iteration | Iteration (built-in) | Two-week planning and execution windows |
| Sub-issues progress | Built-in | Progress visibility for parent Issues |

Work Item classification and shared metadata are managed through GitHub Issue Types and Issue Fields, not duplicated as Project fields.

### Issue Fields

Shared Work Item metadata is managed through GitHub's native Issue Fields feature. These fields are defined at the account level and can be reused across repositories and projects.

#### Configured Fields

| Field | Type | Configuration | Usage |
|---|---|---|---|
| Priority | Single select | Urgent, High, Medium, Low | All Issue Types |
| Estimate | Number | Estimated active effort in hours | Feature, Task, Bug, Chore, Spike |
| Target date | Date | Expected completion date | Epic, Feature |
| Start date | Date | Starter field; not currently used | Deferred |
| Effort | Single select | Starter field; not currently used | Deferred |

#### Field Visibility

- Priority is visible for all Issue Types, including Issues without a type.
- Estimate is visible for Feature, Task, Bug, Chore, and Spike.
- Target date is visible for Epic and Feature.
- Start date and Effort are retained but are not part of the current workflow.

#### Estimation Rules

- Estimate represents active work effort in hours, excluding waiting time.
- Spike Estimate represents the investigation timebox.
- Epic estimates are not tracked initially to avoid double-counting child work.
- Actual Effort is not tracked initially.

#### Priority Rules

Priority represents the relative importance of a Work Item, not an unconditional execution order. Dependencies, readiness, and available capacity must also be considered.

The available values are:

- Urgent
- High
- Medium
- Low

#### Target Date Rules

Target Date represents an expected completion date, not a guaranteed delivery commitment.

It is primarily used for Features and, when meaningful, Epics. It is not routinely assigned to Tasks, Bugs, Chores, or Spikes.

### 8.1 Information Stored in Issue Descriptions

The following information belongs in the Issue description rather than separate Project fields:

- Objective and scope.
- Acceptance Criteria.
- Spec-Kit references and links.
- Dependencies.
- Blocker explanations.
- Relevant decisions and supporting documentation.
- Optional User Stories.

This avoids creating unnecessary Project fields and duplicating information.

### 8.2 Deferred Fields

The following fields are intentionally excluded from the initial configuration:

- Start Date.
- Actual Effort.
- Agent Run ID.
- Agent Execution Status.

They may be introduced when a demonstrated need justifies them.

## 9. Labels

Labels provide supplementary classification and should not duplicate information already represented by Project fields.

### 9.1 Initial Label Set

The only mandatory initial operational Label is:

`blocked`

It indicates that a Work Item cannot currently progress due to an obstacle.

The blocker reason must be documented in the Issue.

### 9.2 Label Rules

The following information must not be duplicated as Labels:

- Work Item Type: use the Type Project field.
- Priority: use the Priority Project field.
- Lifecycle Status: use the Status Project field.

Product-area Labels such as `area:backtesting` or `area:market-data` are deferred.

They may be introduced later if product-area filtering or reporting becomes useful.

## 10. Planning Horizons

Planning is organized into three horizons.

### 10.1 Product Backlog

Contains all known Epics and Features.

Characteristics:

- No mandatory delivery dates.
- Prioritization based on product value and strategic importance.
- Work can remain in Backlog until sufficiently understood.

The product backlog is maintained at Epic and Feature levels. The canonical
planning candidates are recorded in
[`docs/backlog/certus-backlog.yaml`](../backlog/certus-backlog.yaml).

Backlog schema semantics:

- Stable IDs such as `E1` and `E1.1` identify an Epic or Feature.
- `parent` identifies the Epic that owns a Feature.
- `dependencies` lists actual Feature prerequisites. It does not imply that a
  Feature depends on every item in an Epic.
- Epic-level dependencies are informational and are not consumed by the
  GitHub importer or Feature selector.
- `priority: null` means that the importer leaves the GitHub Priority field
  unset instead of assigning a default priority.
- `scope` distinguishes `mandatory-release-1`, `high-priority-non-gating`,
  and `later-release` work. A high-priority optional capability is not a
  Release 1 completion gate.
- `github.issue_number` starts as `null` and is populated only after successful
  GitHub issue creation.

### 10.2 Roadmap

Contains selected Epics and Features with meaningful Target Dates.

Characteristics:

- Represents intended delivery direction.
- Target Dates are planning targets.
- Dates should not be assigned merely to make the roadmap look complete.

### 10.3 Iteration

Contains work selected for a two-week execution window.

Selection should consider:

- Priority.
- Readiness.
- Dependencies.
- Estimate.
- Available capacity.

These are different planning views of the same GitHub Project, not separate Projects.

## 11. Initial GitHub Project Views

The initial GitHub Project should provide the following views:

| View | Layout | Purpose |
|---|---|---|
| Product Backlog | Table | Product-level prioritization |
| Execution Board | Board | Current work by Status |
| Roadmap | Roadmap | Planned Feature and Epic delivery |
| Iteration Planning | Table | Iteration scope, estimates, and assignments |
| All Work Items | Table | Complete searchable work inventory |

An Agent Activity view is deferred until the Agent execution model is designed.

## 12. Issue Templates

GitHub Issue Templates are maintained in:

`.github/ISSUE_TEMPLATE/`

The initial template set consists of:

- `epic.md`
- `feature.md`
- `task.md`
- `bug.md`
- `chore.md`
- `spike.md`

Each template provides a consistent structure for creating its corresponding Work Item type.

### 12.1 Template Design Principles

- Templates should collect only information relevant to their Work Item type.
- Optional sections may remain empty when not applicable.
- Feature templates must include Acceptance Criteria.
- Spike templates must include a Research Question, Timebox, Expected Output, and Decision Criteria.
- Epic templates focus on objectives and expected product outcomes.
- Task templates remain lightweight and execution-oriented.
- Bug templates focus on reproducibility and expected versus actual behavior.
- Chore templates describe the reason and expected technical outcome.

### 12.2 Template and Project Field Separation

Issue Templates define the structure of Issue descriptions.

GitHub Project fields manage Work Item metadata such as Type, Priority, Status, Estimate, and Iteration.

These responsibilities should remain separate.

Templates do not automatically populate every Project field.

### 12.3 Future Automation

The templates may serve as a foundation for future automation.

Possible future capabilities include:

- Creating Issues through GitHub CLI or API.
- Generating Issue descriptions from Spec-Kit artifacts.
- Identifying tasks that require independent tracking.
- Preparing Issue drafts through Agents.
- Linking Issues to parent Features or Epics.
- Adding created Issues to the GitHub Project.
- Populating Project fields.

Automation should initially preserve human review and approval before creating or promoting generated Work Items.

The existence of a template does not imply that these automations are already implemented.

## 13. Deferred Decisions

The following capabilities are intentionally not part of the initial implementation:

- Initiative hierarchy.
- Independent Story Work Item type.
- Actual Effort tracking.
- Start Date field.
- Agent execution status integration.
- Automated Status transitions.
- Automatic conversion of every Spec-Kit task into a GitHub Issue.
- Automatic synchronization of all Spec-Kit artifacts with GitHub Projects.
- Velocity and Burndown reporting.
- Product-area Label taxonomy.
- Additional project-management tools or extensions.

These decisions may be revisited when actual usage demonstrates a need.

## 14. Implementation Status and Next Steps

The management model and GitHub Issue templates/configuration are accepted
documentation. Backlog import automation, automatic issue synchronization,
manual or automated Feature selection, and Agent orchestration are not
currently implemented.

Future implementation should proceed incrementally and should be validated
through real work. Existing GitHub Projects and Issues must not be modified or
deleted as an inferred consequence of documentation changes.

## 15. Change Management

This document is the reference for the agreed initial Certus project-management model.

When a material change is made to the model:

- Update this document.
- Keep the implementation consistent with the accepted decisions.
- Avoid introducing new fields, Work Item types, or automation without a demonstrated need.
- Distinguish accepted decisions from proposals and deferred ideas.

The document should evolve with actual project experience rather than attempting to anticipate every possible future requirement.

---

**Decision principle:** Keep the management model lightweight, visible, and maintainable. The process should support product development, not become a separate product to maintain.