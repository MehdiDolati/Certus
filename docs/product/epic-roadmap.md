# Certus Product Epic Roadmap

**Status:** Proposed sequencing baseline for future Spec Kit feature work
**Prepared:** 2026-11-30
**Audience:** Product owner, researcher, and implementation contributors

## Purpose

This roadmap turns the Certus product direction into a prioritized set of epics that can be decomposed into smaller, independently specifiable features using the repository's Spec Kit workflow.

An epic is a product outcome, not a single Spec Kit specification or an implementation task list. Create a separate feature specification for each coherent user journey inside an epic. Review and approve each specification, plan, and task list before implementation.

This roadmap records the scope choices confirmed for the next implementation sequence:

- First useful release: a human-directed research and evidence workflow with bounded agent-assisted idea intake.
- Initial operating model: solo researcher and local/single deployment.
- Initial market: Forex.
- Data and experiment results: manually entered or referenced initially.
- AI: use a bounded agent for E1 idea intake; defer broader AI assistance until the manual research workflow is useful.
- Persian/RTL: defer the user-facing bilingual feature to a later phase.
- No internal backtesting engine, paper trading, or live broker execution in the first useful release.

## Important alignment note

This roadmap is narrower and differently sequenced than some existing product documents. In particular, [MVP Scope](mvp-scope.md) includes live monitoring and AI assistance in its MVP, while [Feature Map](feature-map.md) places several features in earlier phases than this roadmap does. The Constitution now permits a dedicated Research context, approved initially for research-question ownership. Ownership of datasets and improvement proposals remains undecided and must not be inferred from that decision.

On 2026-11-29, the product owner authorized planning `002-research-question` against its clarified feature specification and this roadmap's scope only. This does not resolve roadmap authority or product-document conflicts for later features.

On 2026-11-30, the product owner promoted agent-assisted research idea refinement to the next E1 feature after create-and-view questions. This does not authorize advanced E10 assistance, automated data acquisition, backtesting, or trading operations.

Before asking Spec Kit to plan features that depend on these differences:

1. Decide whether this roadmap replaces the conflicting MVP priorities or is only an additional staged roadmap.
2. Reconcile the product documents that will be treated as authoritative input.
3. Explicitly resolve context boundaries in the architecture guidance and constitution. Research-question ownership is resolved; do not infer ownership of datasets or improvement proposals, and do not let a generated plan bypass a constitutional rule.
4. Keep test-first requirements mandatory. The constitution requires tests, even though the task template describes test tasks as optional.

Until these items are resolved, use this document as the proposed sequencing guide, not as permission to ignore binding architecture or development rules.

## Product outcome

The first useful release should let a researcher complete and revisit this loop:

```text
Idea conversation (optional user-provided files/links)
    -> one or more Question / Observation drafts, individually approved before persistence
       OR a retained not-worth-pursuing outcome
    -> observation and hypothesis
    -> dataset and provenance
    -> experiment plan and manual result
    -> evidence and evaluation
    -> human decision
    -> linked strategy definition
```

After idea intake, each research and evidence step should be traceable and human-reviewed. Dataset acquisition and experiment execution remain manual; backtesting and trading execution are excluded. Failed, rejected, and inconclusive work remains part of the research record.

## Recommended phases

### Phase 0 — Align product and delivery rules

Resolve the conflicting scope and architecture inputs before creating feature plans. This is a prerequisite phase, not a request to build general-purpose infrastructure.

### Phase 1 — Deliver a dependable solo research workspace

Start with durable research-question capture and agent-assisted idea refinement. Then build the human-directed workflow for hypotheses, datasets, experiments, results, evidence, decisions, and strategy references. Keep market-data acquisition and experiment execution manual.

### Phase 2 — Improve research discovery and external workflows

Make previous research easier to retrieve and standardize the import of external tool results when actual use demonstrates the need.

### Phase 3 — Govern strategy transitions and extend bounded AI assistance

Establish evidence-based lifecycle gates before adding advanced AI research assistance or strategy promotion workflows. The initial agent-assisted idea-refinement workflow is an E1 intake capability; it does not authorize strategy promotion or trading.

### Phase 4 — Extend data, operations, localization, and improvement management

Add these capabilities as independent increments. Live execution remains a separate, late-stage decision and must not be inferred from monitoring or AI recommendations.

## Epic catalog

### E0 — Align the product roadmap and architecture

**Priority:** Prerequisite  
**Outcome:** Product scope, architecture constraints, and SDD inputs agree well enough to plan features without hidden conflicts.

**Includes**

- Confirm this roadmap's authority relative to the existing MVP and feature-map documents.
- Research-question ownership is assigned to the dedicated Research context. Resolve dataset and improvement-proposal ownership when a feature depends on those artifacts.
- Resolve material persistence and dataset-storage questions when a feature depends on them.
- Identify current implementation that can be reused rather than replaced.
- Preserve the Spec Kit requirement to review specifications and plans before implementation.

**Exit criteria**

- The first-release scope is documented consistently.
- Architecture rules support the chosen context boundaries.
- Feature plans can cite a clear, current set of product and architecture documents.

**Not included:** Building a generic plugin platform, microservices, or infrastructure without a feature-driven need.

---

### E1 — Provide a dependable solo research workspace

**Priority:** First useful release  
**Outcome:** A solo researcher can capture and revisit research questions, refine ideas through a human-directed agent conversation, and retain individually approved Question / Observation artifacts or a not-worth-pursuing outcome.

**Candidate Spec Kit features**

- Create and view a research question.
- Chat with an agent about an idea, optionally sharing files or links, and receive clarifying questions until one or more Question / Observation drafts are ready or the agent recommends not pursuing the idea. Each draft requires individual human approval before persistence. This is the next implementable feature after create-and-view; see the [feature specification](../../specs/003-agent-assisted-research-intake/spec.md).
- Update or change the status of a research question.
- Show related research artifacts from a question.

**Includes**

- A local, single-researcher workflow.
- Persistent records, stable identifiers, timestamps, and clear validation feedback.
- Agent-assisted intake uses only researcher-provided messages, files, links, and an optional source question. Draft artifacts require individual human approval; the researcher decides whether to pursue generated ideas.
- Forex is the initial research context; no market-data connection is required for idea refinement.
- Only the storage, backup, configuration, and audit behavior required by the selected user journeys.

**Not included:** Multi-user tenancy, hosted collaboration, or a new identity platform unless a concrete requirement emerges. E1 agent intake does not include provider-based market-data ingestion, backtesting, experiment execution, strategy deployment, or trading operations.

**Depends on:** E0 and the create-and-view research-question capability. The intake feature must resolve provider disclosure, shared-file handling, and user-provided-link retrieval constraints before implementation. E2 and E3 are not prerequisites for idea intake.

---

### E2 — Capture observations and manage hypotheses

**Priority:** First useful release  
**Outcome:** Researchers can turn an idea into a reviewable, falsifiable hypothesis.

**Candidate Spec Kit features**

- Record a dated observation with its source and context.
- Create a hypothesis linked to a question and supporting observations.
- Record assumptions, expected behavior, and falsification criteria.
- Accept, reject, defer, or revise a hypothesis with human attribution.

**Includes**

- Origin and review status for each hypothesis.
- Clear distinction between observation, assumption, and interpretation.
- Retention of rejected or inconclusive hypotheses.

**Not included:** Automatically treating AI-generated content as accepted research.

**Depends on:** E1.

---

### E3 — Register datasets and preserve provenance

**Priority:** First useful release  
**Outcome:** Researchers can identify the exact data used by a research activity and understand its known quality.

**Candidate Spec Kit features**

- Register a manually supplied dataset or external file reference.
- Record source/provider, instruments, timeframe, date range, and configuration.
- Associate validation results with the exact dataset record/version.
- Detect or represent revisions to a dataset so past results are not silently attributed to changed data.

**Includes**

- Forex as the initial market.
- Dataset metadata, lineage, and a stable identity/fingerprint appropriate to the chosen storage approach.
- Reuse of the existing data-validation integration where appropriate.

**Not included:** Automated provider ingestion, a data lake, or strategy-performance conclusions from data-quality checks.

**Depends on:** E0. E2 may proceed independently if it does not require dataset links; experiment work that depends on datasets requires E3.

---

### E4 — Plan experiments and record manual runs

**Priority:** First useful release  
**Outcome:** Researchers can define a controlled test, perform it in an external tool or manually, and record the result in Certus.

**Candidate Spec Kit features**

- Create an experiment plan linked to a hypothesis.
- Capture dataset, strategy/configuration reference, timeframe, method, and assumptions.
- Record a manual experiment run and its status.
- Attach or reference reports and outputs.
- Record failure and inconclusive outcomes.

**Includes**

- Manual execution as a first-class workflow.
- Enough inputs to explain what was tested and support later reproducibility.

**Not included:** Internal backtest execution or assumptions that external tools expose APIs.

**Depends on:** E2 and E3 for the complete research loop. A minimal experiment record may be specified earlier only if it remains useful without dataset/version behavior being implied.

---

### E5 — Evaluate evidence and record research decisions

**Priority:** First useful release  
**Outcome:** Researchers can explain what the results show, what they do not show, and what they decided to do next.

**Candidate Spec Kit features**

- Attach evidence to an experiment run or hypothesis.
- Separate observed results, interpretation, assumptions, and limitations.
- Record a human decision and its rationale.
- Preserve rejected, inconclusive, and “needs more evidence” outcomes.

**Includes**

- Traceability from question and hypothesis through experiment, evidence, and decision.
- Explicit distinction between a test result and validated evidence.

**Not included:** Automatic production approval based on a metric or AI recommendation.

**Depends on:** E2 and E4.

---

### E6 — Define strategy candidates and versions

**Priority:** First useful release / early follow-on  
**Outcome:** Researchers can represent a candidate strategy and link each version to its research basis.

**Candidate Spec Kit features**

- Register a strategy candidate from research.
- Create and view a strategy specification/version.
- Link versions to experiments, evidence, and decisions.
- Preserve earlier versions when the specification changes.

**Includes**

- Stable references to strategy configuration and supporting research.
- A distinction between candidate, approved strategy, and deployed instance.

**Not included:** Code generation, autonomous modification, or live activation.

**Depends on:** E5.

---

### E7 — Search and navigate research history

**Priority:** First useful release completion  
**Outcome:** Researchers can find prior work—including negative results—and follow its relationships.

**Candidate Spec Kit features**

- Search and filter research artifacts by terms and structured metadata.
- Navigate from question to hypothesis, experiment, evidence, decision, and strategy.
- Find previous work by instrument, timeframe, dataset, status, or outcome where supported.

**Includes**

- Useful retrieval of failed, rejected, and inconclusive research.
- Links that make provenance visible to a human reviewer.

**Not included:** Vector databases or natural-language AI search before ordinary search demonstrates a limitation.

**Depends on:** E1–E6 for the artifacts being indexed.

---

### E8 — Standardize StrategyQuant X result submission

**Priority:** Follow-on, driven by researcher usage  
**Outcome:** Researchers can bring SQX results into a consistent, traceable Certus experiment record.

**Candidate Spec Kit features**

- Define and validate a manual SQX result-submission format.
- Attach SQX reports and relevant configuration to a run.
- Compare imported information against the linked dataset and strategy references.

**Includes:** Manual user submission and explicit provenance.

**Not included:** UI automation or a presumed SQX API.

**Depends on:** E3–E5. Consider implementing only after generic manual result capture exposes real friction.

---

### E9 — Govern strategy lifecycle transitions

**Priority:** Before paper or production promotion  
**Outcome:** Strategies move through defined stages only when the required evidence and approvals exist.

**Candidate Spec Kit features**

- Define lifecycle states and valid transitions.
- Define evidence requirements and responsible approver for each critical transition.
- Record approval, rejection, deferral, and rollback history.
- Separate strategy validation/approval from deployment authorization.

**Includes:** Human authorization for production, capital allocation, and material risk-limit changes.

**Not included:** A strategy progressing solely because an AI agent recommends it.

**Depends on:** E5–E6. Required before E13 or E14 can promote strategies operationally.

---

### E10 — Extend bounded AI research assistance

**Priority:** After the manual research loop and E1 idea intake
**Outcome:** AI can assist with defined research tasks beyond initial idea refinement while the human remains responsible for review and decisions.

**Candidate Spec Kit features**

- Summarize selected research records.
- Suggest hypotheses from recorded observations for human review.
- Analyze submitted experiment results with evidence and limitations cited.

**Includes**

- Versioned agent instructions and structured outputs.
- Explicitly scoped tool access and provider-neutral integration.
- Execution history, failures, duration, and cost tracking.

**Not included:** Autonomous deployment, live trading, unrestricted tools, mandatory multi-agent collaboration, or the initial idea-intake conversation specified under E1.

**Depends on:** E2, E4, E5, and the relevant observability/permission decisions.

---

### E11 — Integrate Forex market-data providers

**Priority:** After manual data workflows establish provider needs  
**Outcome:** Certus can acquire Forex data through replaceable provider adapters.

**Candidate Spec Kit features**

- Define canonical data and provider contracts.
- Import provider data while retaining source and configuration provenance.
- Report provider errors and data-quality results without treating data quality as strategy performance.

**Includes:** Adapter-based integration behind stable contracts.

**Not included:** Supporting several providers or asset classes without demonstrated demand.

**Depends on:** E3 and a selected provider/use case.

---

### E12 — Add Persian localization and RTL support

**Priority:** Deferred, but part of the product vision  
**Outcome:** Users can switch between English and Persian while retaining their current page and workflow state.

**Candidate Spec Kit features**

- Translate application interface labels and messages.
- Implement correct RTL layout and mixed Persian/English rendering.
- Format dates, numbers, percentages, symbols, tables, and charts correctly.
- Preserve current route, form values, and selection when switching language.

**Includes:** A controlled bilingual glossary for research and trading terms.

**Not included:** Translating user-authored research content automatically.

**Depends on:** The UI patterns to be localized; defer the full UX, not the decision to keep UI text separate from domain data.

---

### E13 — Observe paper-trading and operational behavior

**Priority:** Later operational phase  
**Outcome:** Researchers can observe a strategy in a non-live environment and capture operational feedback.

**Candidate Spec Kit features**

- Register a paper deployment tied to an approved strategy version.
- Record positions, performance, execution quality, and operational status.
- Generate alerts and review requests.
- Compare observed behavior with expected behavior.

**Includes:** Human-reviewed alerts and recommendations.

**Not included:** Automatic intervention or live order execution.

**Depends on:** E6 and E9. Requires explicit deployment and data-source scope.

---

### E14 — Govern production execution and capital changes

**Priority:** Future; separate explicit product decision required  
**Outcome:** Authorized operators can deploy and manage live strategies with auditable controls.

**Candidate Spec Kit features**

- Add broker/platform adapters with separately controlled read/write capabilities.
- Require approval for deployment, capital allocation, and material risk changes.
- Record deployment configuration, incident response, rollback, and retirement.
- Enforce separation between research, paper, and production environments.

**Includes:** Explicit authorization, operational safeguards, and audit trails.

**Not included:** AI agents bypassing approval or changing their own permissions.

**Depends on:** E9 and operational learning from E13, plus security, credential, and incident-response decisions.

---

### E15 — Manage improvement proposals

**Priority:** Future; begin with human-supervised proposals  
**Outcome:** Certus can capture, test, approve, and measure proposed improvements to processes or components.

**Candidate Spec Kit features**

- Create a proposal linked to observed evidence and a target process/component.
- Record expected outcome, evaluation criteria, risks, validation method, and rollback.
- Record approval, implementation version, actual result, and lessons learned.
- Preserve unsuccessful attempts as knowledge.

**Includes:** Improvement management logically independent from the components it evaluates.

**Not included:** An autonomous self-modification engine or any ability to redefine its governing objectives or authorization boundaries.

**Depends on:** Sufficient execution history and evaluation feedback from the relevant component.

## Dependency overview

```text
E0
└── E1
    └── E2 ───────────────┐
        └── E3 ──┐        │
                 └── E4 ──┴── E5 ── E6 ── E7
                              │       │
                              ├── E8  ├── E9 ── E13 ── E14
                              └── E10 │
E3 ── E11                         E12 (UI-dependent)
Operational/evaluation feedback ── E15
```

This is a product dependency guide, not a requirement to build every upstream epic as a large release. Each feature specification should state its real prerequisites and remain independently testable where practical.

## How to turn epics into Spec Kit features

Use the repository's Spec Kit workflow one feature at a time:

```text
/speckit-specify <one user-visible feature and its boundaries>
/speckit-clarify
/speckit-plan
/speckit-tasks
/speckit-analyze
/speckit-implement
```

Review and approve `spec.md`, `plan.md`, and `tasks.md` before moving to the next command. Do not run the full workflow if you intend to stop before implementation.

### Feature-sizing guidance

- One feature should deliver one coherent user outcome, not an entire epic.
- Include explicit in-scope and out-of-scope behavior.
- Write user scenarios that can be tested independently.
- Identify assumptions and unresolved decisions; do not silently invent policy.
- Require tests derived from acceptance criteria before implementation, consistent with the constitution.
- Ask for the smallest architecture change that satisfies the feature; avoid adding future infrastructure speculatively.
- Update the relevant product, architecture, and spec index documents as decisions become authoritative.

### Suggested first Spec Kit feature

Start with **Create and view a research question**, an independently useful slice of E1/E2. Keep it manual and local. Exclude hypothesis lifecycle, AI, provider ingestion, experiment execution, and trading operations from that first feature. Once its spec, plan, and tasks are reviewed, proceed to observation capture and hypothesis management.

## Definition of first useful release

The first useful release is complete when a solo Forex researcher can:

1. Record a research question and its observations.
2. Formulate and review a hypothesis with assumptions and falsification criteria.
3. Register the dataset used and identify its provenance.
4. Define an experiment and manually record its run and results.
5. Link evidence, limitations, and a human decision.
6. Create a strategy candidate/version linked back to that research.
7. Retrieve the full history, including rejected and inconclusive work.

Internal backtesting, automated data-provider ingestion, AI assistance, Persian UI, paper trading, and live broker execution are not prerequisites for this release.
