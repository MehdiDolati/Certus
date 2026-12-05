# Certus Feature Map

**Status:** Active product capability and backlog-derivation map

## Purpose

This document maps user-visible and system-level outcomes to the authoritative
Epic structure in [epic-roadmap.md](epic-roadmap.md). It is derived from the
product vision and principles and must not redefine the [Release 1 Scope](release-1-scope.md).

The Feature Map does not define implementation details or acceptance criteria.
Those belong in individual Feature Specifications.

## Scope Classifications

- **Mandatory Release 1:** required for an independently usable, human-controlled
  Release 1 research workflow.
- **High-priority, non-gating:** strategically important and potentially
  deliverable incrementally during or after Release 1, but not a completion gate.
- **Later release:** a valid product capability outside Release 1.
- **Long-term capability:** strategic direction that may extend beyond later
  release plans.
- **Explicitly excluded from Release 1:** not required now and requiring a
  separate product decision before commitment.

Scope classification is separate from implementation status. A planned feature
is not necessarily implemented, partially implemented, or designed.

## Cross-Cutting Release 1 Constraints

These requirements apply to relevant architecture and UI work rather than
forming a standalone Epic or Feature:

- Persian/English and RTL/LTR must be considered from the beginning.
- Language and layout direction must not be embedded in domain meaning or
  persisted research artifacts.
- Interface work must use localization-ready presentation patterns.
- A representative Release 1 workflow must be able to render in LTR and RTL.
- Complete translations, automatic translation of user-authored research, and
  a complete language-switching experience are later capabilities.

## Entry-Path Model

Release 1 has two entry paths:

```text
Direct entry:
formulated research question

AI-assisted entry:
raw idea / observation / question / link
    -> proposed research-question draft
    -> human review

Both paths converge at:
human-reviewed research question
    -> observations and hypotheses
    -> datasets and provenance
    -> experiment planning and manual results
    -> evidence and human decisions
    -> strategy candidates and versions
    -> basic linked research-history navigation
```

The AI-assisted path does not replace or create a second downstream workflow.

---

# E0 — Align the product roadmap and architecture

## Feature E0.1 — Establish the Release 1 architecture baseline

- **Identifier:** E0.1
- **Description:** Align product scope, bounded-context ownership, persistence,
  UI boundaries, and Spec Kit inputs sufficiently that mandatory Release 1
  features can be specified without hidden conflicts. Include localization-ready
  presentation boundaries and RTL/LTR-aware UI patterns as cross-cutting
  requirements.
- **Scope classification:** Mandatory Release 1 supporting capability
- **Dependencies:** Release 1 Scope; relevant architecture guidance
- **Implementation status:** Status must be checked in the repository; this map
  does not imply implementation from the presence of this planning feature.

---

# E1 — Provide a dependable solo research workspace

## Feature E1.1 — Direct research-question entry

- **Identifier:** E1.1
- **Description:** Create, list, retrieve, and view an already formulated
  research question directly without AI or external providers.
- **Scope classification:** Mandatory Release 1
- **Dependencies:** E0

## Feature E1.2 — Review a research question

- **Identifier:** E1.2
- **Description:** View and navigate a saved question and related research
  artifacts, while preserving exact human-authored question content.
- **Scope classification:** Mandatory Release 1
- **Dependencies:** E1.1

## Feature E1.3 — AI-assisted idea refinement

- **Identifier:** E1.3
- **Description:** Refine a raw idea, observation, question, or approved
  link/context into a proposed research question for individual human review.
  Approved drafts enter the same downstream research workflow as direct entry.
- **Scope classification:** High-priority, non-gating
- **Dependencies:** E0; AI provider behavior and shared-context handling remain
  feature-specification decisions

AI-assisted refinement may be delivered incrementally during Release 1 or after
it. It must remain high priority and must not delay or determine manual workflow
completion.

---

# E2 — Capture observations and manage hypotheses

## Feature E2.1 — Record observations and hypotheses

- **Identifier:** E2.1
- **Description:** Record a dated observation or formulate a linked, falsifiable
  hypothesis while keeping observation, assumption, interpretation, and
  hypothesis meanings distinct.
- **Scope classification:** Mandatory Release 1
- **Dependencies:** E1

## Feature E2.2 — Review and update research propositions

- **Identifier:** E2.2
- **Description:** Preserve human review, revision, rejection, deferral, and
  inconclusive states for observations and hypotheses with their rationale.
- **Scope classification:** Mandatory Release 1
- **Dependencies:** E2.1

---

# E3 — Register datasets and preserve provenance

## Feature E3.1 — Register datasets and references

- **Identifier:** E3.1
- **Description:** Manually register a dataset or reference an external dataset
  with provenance sufficient to identify the data used by a research activity.
- **Scope classification:** Mandatory Release 1
- **Dependencies:** E0

**Explicitly excluded from Release 1:** automatic market-data acquisition,
provider integration, automatic ingestion, and automatic dataset updates.

---

# E4 — Plan experiments and record manual runs

## Feature E4.1 — Plan and record a manual experiment

- **Identifier:** E4.1
- **Description:** Define an experiment plan, link it to a hypothesis and
  dataset, and manually record external execution status, configuration,
  run outputs, and results.
- **Scope classification:** Mandatory Release 1
- **Dependencies:** E2 and E3

The experiment is performed outside Certus when necessary. Certus does not
execute or internally backtest the experiment in Release 1.

**Explicitly excluded from Release 1:** internal backtesting, automated
experiment execution, and assumptions of external-tool APIs.

---

# E5 — Evaluate evidence and record research decisions

## Feature E5.1 — Link evidence and assess limitations

- **Identifier:** E5.1
- **Description:** Link manually supplied evidence to an experiment or
  hypothesis, separate observations from interpretation and assumptions, and
  preserve limitations and provenance.
- **Scope classification:** Mandatory Release 1
- **Dependencies:** E2 and E4

## Feature E5.2 — Record a human research decision

- **Identifier:** E5.2
- **Description:** Record an accepted, rejected, inconclusive, or needs-more-
  evidence decision together with human rationale.
- **Scope classification:** Mandatory Release 1
- **Dependencies:** E5.1

This is a research decision, not strategy production approval or deployment
authorization.

---

# E6 — Define strategy candidates and versions

## Feature E6.1 — Register and version strategy candidates

- **Identifier:** E6.1
- **Description:** Register a strategy candidate and maintain candidate or
  strategy specification versions linked to their supporting research,
  experiments, evidence, and decisions.
- **Scope classification:** Mandatory Release 1
- **Dependencies:** E5

**Explicitly excluded from Release 1:** promotion to an operational strategy,
code generation, autonomous modification, deployment, paper/live activation,
and monitoring.

---

# E7 — Search and navigate research history

## Feature E7.1 — Navigate linked research history

- **Identifier:** E7.1
- **Description:** List and follow links from questions through observations,
  hypotheses, datasets, experiments, evidence, decisions, and strategy candidates
  or versions, including rejected and inconclusive work.
- **Scope classification:** Mandatory Release 1
- **Dependencies:** E1 through E6

Basic structured listing and filtering may be included only as navigation.

**Explicitly excluded from Release 1:** advanced full-text, semantic/vector,
and natural-language search.

---

# E8 — Standardize StrategyQuant X result submission

## Feature E8.1 — Submit external tool results manually

- **Identifier:** E8.1
- **Description:** Submit externally produced StrategyQuant X reports and
  configuration through a consistent, provenance-preserving manual record.
- **Scope classification:** Later release
- **Dependencies:** E3, E4, and E5
- **Deferral reason:** Only add this standard format after generic manual
  experiment result capture demonstrates the need.

It does not imply UI automation or a presumed StrategyQuant X API.

---

# E9 — Govern strategy lifecycle transitions

## Feature E9.1 — Record strategy lifecycle and approval history

- **Identifier:** E9.1
- **Description:** Define strategy lifecycle states and preserve evidence-based
  approval, rejection, deferral, rollback, and responsible-human decisions.
- **Scope classification:** Later release
- **Dependencies:** E5 and E6

This capability governs later operational promotion and does not change Release 1
candidate or version recording.

---

# E10 — Extend bounded AI research assistance

## Feature E10.1 — Assist with selected bounded research tasks

- **Identifier:** E10.1
- **Description:** Summarize approved research records, propose hypotheses for
  human review, or analyze submitted experiment results with traceable evidence
  and limitations.
- **Scope classification:** Later release
- **Dependencies:** E2, E4, E5, and applicable governance decisions

It is broader AI assistance distinct from E1.3 AI-assisted idea refinement,
which remains high priority and is independently mapped.

---

# E11 — Integrate Forex market-data providers

## Feature E11.1 — Acquire Forex data through provider adapters

- **Identifier:** E11.1
- **Description:** Import Forex data through replaceable provider contracts while
  retaining source, configuration, and provenance.
- **Scope classification:** Later release
- **Dependencies:** E3

**Explicitly excluded from Release 1:** automatic data acquisition and provider
integration.

---

# E13 — Observe paper-trading and operational behavior

## Feature E13.1 — Register and observe a paper deployment

- **Identifier:** E13.1
- **Description:** Register a paper deployment of an approved strategy and
  record positions, performance, execution quality, and operational status.
- **Scope classification:** Later release
- **Dependencies:** E6 and E9

**Explicitly excluded from Release 1:** paper/live monitoring, deployment,
automated intervention, and live order execution.

---

# E14 — Govern production execution and capital changes

## Feature E14.1 — Authorize and record production operations

- **Identifier:** E14.1
- **Description:** Record authorized deployment, broker integration, capital
  changes, risk changes, rollback, incident response, and retirement.
- **Scope classification:** Later release
- **Dependencies:** E9 and E13

**Explicitly excluded from Release 1:** production execution and autonomous
capital or risk decisions.

---

# E15 — Manage improvement proposals

## Feature E15.1 — Record and evaluate improvement proposals

- **Identifier:** E15.1
- **Description:** Link a human-supervised improvement proposal to evidence,
  expected outcomes, evaluation criteria, implementation, results, and lessons.
- **Scope classification:** Later release
- **Dependencies:** sufficient execution and evaluation history

It does not imply autonomous self-modification.

---

## Later Knowledge Capability — Advanced research search

- **Scope classification:** Later release / Long-term capability
- **Description:** Advanced full-text, semantic, vector, or natural-language
  retrieval of research knowledge.
- **Epic mapping:** Not assigned an Epic in the roadmap. It must not create a
  second Epic numbering system and should be considered for a later Feature
  under an appropriate existing or newly approved Epic.

---

# Long-Term Operational and Knowledge Capabilities

The following remain part of the product vision but are not Release 1
capabilities:

- Production strategy lifecycle and retirement.
- Closed-loop real-world performance feedback.
- Portfolio and risk governance.
- Advanced market intelligence and additional asset classes.
- Bounded multi-agent collaboration.
- Broader knowledge agents and natural-language knowledge retrieval.
- Continuous improvement and autonomous-research limits governed by explicit
  product decisions.

These capabilities must not be represented as independently implemented or
committed because they appear in this feature map.
