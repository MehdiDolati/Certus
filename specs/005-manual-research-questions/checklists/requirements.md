# Specification Quality Checklist: Manual Research Questions

**Purpose**: Validate specification completeness and quality before proceeding to planning
**Created**: 2026-12-08
**Validated**: 2026-12-08 (review — two items reopened, see Notes)
**Feature**: [spec.md](../spec.md)

## Content Quality

- [x] No implementation details (languages, frameworks, APIs)
- [x] Focused on user value and business needs
- [x] Written for non-technical stakeholders
- [x] All mandatory sections completed

## Requirement Completeness

- [x] No [NEEDS CLARIFICATION] markers remain
- [ ] Requirements are testable and unambiguous
  - Reopened. Four ambiguities block deterministic AC tests:
    1. FR-004 requires "newest first" but gives no tie rule for equal `CreatedAt`; `data-model.md` states tie ordering is unspecified.
    2. FR-002 and FR-005 refer to "its stable reference" without requiring the researcher to be able to obtain it, so AC-005's "distinct references" and AC-007's "directly by reference" are open to interpretation.
    3. FR-006 and AC-007 say "creation date", while FR-002 requires a creation time in UTC; display granularity and time zone are unspecified.
    4. AC-003 and AC-009 do not pin the failure wording, so pass/fail depends on reviewer judgment.
- [x] Success criteria are measurable
- [x] Success criteria are technology-agnostic (no implementation details)
- [x] All acceptance scenarios are defined
- [x] Edge cases are identified
  - Incomplete. Not covered: concurrent or duplicate submission, equal timestamps, a malformed (non-GUID) reference reaching the detail route, very long text, and "save committed but list refresh failed" — an outcome the [plan](../plan.md) and [Dashboard contract](../contracts/dashboard-research-questions.md) introduce without a corresponding scenario.
- [x] Scope is clearly bounded
- [x] Dependencies and assumptions identified

## Feature Readiness

- [x] All functional requirements have clear acceptance criteria
  - FR-to-AC coverage is complete, but `specs/README.md` requires a Test Mapping table linking acceptance criteria to test methods, and this spec has none.
- [x] User scenarios cover primary flows
- [ ] Feature meets measurable outcomes defined in Success Criteria
  - Reopened. This asserts a runtime outcome that a specification review cannot establish, and current implementation evidence does not support it: SC-003's zero-provider-call claim is static-only (no recording-adapter run), and SC-001's "reopened by the same reference after a restart" is proven only by an in-process host restart over one open in-memory SQLite connection, not by restarting the Dashboard against SQL Server. Restore this item once the [quickstart's](../quickstart.md) provider-sentinel and isolated SQL Server restart checks have been executed.
- [x] No implementation details leak into specification

## Notes

- Review 2026-12-08: 15 of 17 items hold. "Requirements are testable and unambiguous" and "Feature meets measurable outcomes defined in Success Criteria" are reopened above, with the evidence recorded on each item.
- AC-001 through AC-009 cover FR-001 through FR-008 — verified: FR-001 (AC-001), FR-002 (AC-001, AC-005, AC-007), FR-003 (AC-002), FR-004 (AC-005, AC-006, AC-007), FR-005 (AC-007, AC-008), FR-006 (AC-005, AC-007), FR-007 (AC-004), FR-008 (AC-003, AC-009).
- The checklist validates the specification, not the running application. Use the existing Research Question feature as the baseline for verifying E1.1.
