# Certus Release 1 Scope

- **Status:** Approved
- **Prepared:** 2026-12-02
- **Scope:** First release boundary and completion criteria
**Authority:** This document is the authoritative source for Release 1 inclusion and completion.

---

## 1. Purpose

This document defines the approved product boundary for Certus Release 1. It identifies the mandatory manual research workflow, the high-priority AI-assisted product path, explicit exclusions, and observable completion criteria.

Certus has two important product-level research entry paths: direct entry using an already formulated research question, and AI-assisted refinement of an initial idea into a research question. For Release 1, the **manual, human-controlled, traceable research workflow is mandatory** and must be independently usable without AI. AI-assisted refinement is a strategically important, high-priority differentiating capability, but it is not a Release 1 completion requirement and must not delay the manual workflow.

This scope reflects the product-owner decisions recorded in [Spike #35](https://github.com/MehdiDolati/Certus/issues/35) and the repository documents listed under [Source basis](#2-source-basis-and-decision-status).

## 2. Source basis and decision status

### 2.1 Approved decisions

The following are approved product-owner decisions for Release 1:

1. Release 1 delivers a manual, human-controlled, traceable research workflow.
2. At the product level, Certus has two important research entry paths:
   - Direct entry using an already formulated research question.
   - AI-assisted refinement of a raw idea, observation, question, or link into a research question.
3. Only the manual research workflow is a mandatory Release 1 capability, and it must be fully usable without AI.
4. AI-assisted idea refinement is a strategically important, high-priority differentiating capability. It may be delivered incrementally during Release 1 if feasible, but it is not a Release 1 completion criterion. Release 1 must not be delayed because it is incomplete, and its priority must remain high even if full delivery is scheduled after Release 1.
5. The mandatory Release 1 workflow supports research questions; observations and hypotheses; manually registered datasets or external dataset references with provenance; experiment planning and manual execution/result recording; evidence and research decisions; strategy candidates/versions linked to research; and basic listing/navigation of linked research history, including rejected and inconclusive results.
6. A separate Research Project container is not required initially.
7. Release 1 does not require automatic market-data acquisition or provider integration, internal backtesting, strategy deployment or paper/live monitoring, autonomous research or strategy decisions, multi-agent orchestration, advanced search, or natural-language retrieval.
8. Architecture must account for future Persian/English localization and RTL/LTR support from the beginning. Complete bilingual content for every Release 1 feature is not required.
9. The initial operating model is a solo researcher using a single deployment, unless repository evidence or existing approved decisions indicate otherwise.

### 2.2 Documented facts

- [Spike #35](https://github.com/MehdiDolati/Certus/issues/35) records the product-owner decision that a dedicated Release Scope document will become the authority for first-release inclusion and completion, and that the Epic Roadmap, MVP Scope, and Feature Map must subsequently be reconciled with it.
- The [Epic Roadmap](./epic-roadmap.md) is marked “Proposed sequencing baseline” and documents unresolved conflicts with the [MVP Scope](./mvp-scope.md) and [Feature Map](./feature-map.md).
- The [Research Question specification](../../specs/002-research-question/spec.md) assumes a solo researcher and local/single deployment. The Epic Roadmap also describes a solo researcher and local/single deployment.
- The [Agent-Assisted Research Idea Refinement specification](../../specs/003-agent-assisted-research-intake/spec.md) defines a human-reviewed workflow and additional provider, shared-content, and artifact-approval behavior.
- The [Product Vision](./vision.md), [Product Principles](./principles.md), [Capabilities](./capabilities.md), [Business Goals](./business-goals.md), and [Product Domain Model](./domain-model.md) describe broader product intent and lifecycle concepts; they do not all define the same first-release boundary.

### 2.3 Interpretations and recommendations

- **Interpretation:** Both entry paths are important at the product level, but only the manual workflow is mandatory for Release 1. AI-assisted refinement remains high priority and may be delivered incrementally during Release 1 or scheduled after it; its incompleteness does not block Release 1 completion.
- **Recommendation:** Deliver the manual workflow as the first independently usable increment. Start AI-assisted refinement early where feasible, deliver it in small, reviewable increments, and preserve its high priority in the roadmap and backlog even if its full delivery follows Release 1.
- **Operating-model assumption:** The approved decision specifies one solo researcher and one deployment. The Epic Roadmap and Research Question specification further describe a local/single deployment. This scope uses local/single deployment as the documented planning assumption, without treating local hosting as an immutable product requirement.

## 3. Product outcome

A researcher can begin directly with an already formulated question and follow the mandatory Release 1 manual workflow. At the product level, a second important path uses AI to refine an initial idea into a research question; that path is high priority but is not required for Release 1 completion.

```text
MANDATORY RELEASE 1:
Direct entry: formulated research question
       -> observations and hypotheses
       -> manually registered or referenced dataset and provenance
       -> experiment plan and manually recorded run/results
       -> evidence and human research decision
       -> linked strategy candidate/version
       -> basic listing and navigation of the research history

HIGH-PRIORITY PRODUCT PATH (NOT A RELEASE 1 COMPLETION GATE):
Raw idea / observation / question / link
       -> AI-assisted refinement
       -> human review of proposed research question
       -> shared research workflow above
```

The paths differ in how the initial research question is obtained and converge at a human-reviewed research question. The manual path is the required Release 1 entry path. When implemented, the AI path uses the same downstream research records and decisions, but must not be required to create, continue, or retrieve research through the manual path.

## 4. Operating model and product boundaries

### 4.1 Users and deployment

- Release 1 is designed for a solo researcher using one Certus deployment.
- The current documented deployment assumption is local/single-user, as stated in the Epic Roadmap and Research Question specification.
- Multi-user tenancy, hosted collaboration, and role-based team workflows are not Release 1 requirements.
- Whether a hosted single-user deployment should also be supported remains open; see [Open questions](#11-open-questions).

### 4.2 Human control

- Researchers remain responsible for reviewing observations, hypotheses, evidence, and AI-produced drafts.
- Research and strategy decisions are made by a human.
- An AI-generated formulation is a proposal for human review, not an accepted research conclusion or authorization to trade.
- Release 1 does not require a separate Research Project container. Questions and their linked artifacts can be organized without that hierarchy.

### 4.3 Research market

Forex remains the initial research market, consistent with the [Product Vision](./vision.md), [Epic Roadmap](./epic-roadmap.md), and existing research specifications. Supporting other asset classes is not a Release 1 requirement.

## 5. Release 1 capability tiers

### 5.1 Mandatory: usable manual research workflow

The following capabilities are required for the manual workflow to be considered complete:

1. Create, list, and view a research question entered by the researcher.
2. Record observations and hypotheses and relate them to the question and supporting research.
3. Register a dataset manually or reference an external dataset, retaining provenance sufficient to identify the data used.
4. Plan an experiment and manually record its execution and results. Execution may occur outside Certus.
5. Link evidence to research and record a human decision, including rejected and inconclusive outcomes.
6. Create strategy candidates/versions and link them to their supporting research.
7. List and navigate linked research history at a basic level, including rejected and inconclusive records.
8. Persist research records so they remain available after the application is restarted.
9. Keep the workflow usable when no AI provider is configured or available.

The precise required fields for provenance, experiment results, and decisions must be settled in the relevant feature specifications. This scope does not prescribe a dataset storage technology or a validation methodology.

### 5.2 High-priority product capability: AI-assisted idea refinement

AI-assisted refinement is a strategically important, high-priority differentiating product capability. It is not a mandatory Release 1 capability or Release 1 completion criterion. It may be delivered incrementally during Release 1 if feasible, or its full delivery may be scheduled after Release 1. In either case, it must remain high priority in the product roadmap and backlog and must not delay the manual Release 1 workflow.

The product path accepts a raw idea, observation, question, or researcher-provided link and assists in refining it into a research question. The researcher reviews the proposed result. AI assistance must not silently persist an accepted question or make a research or strategy decision.

Where delivery begins during Release 1, prioritize early increments that can be reviewed independently. A partial or unavailable AI path must not block Release 1 completion or continued use of the manual workflow.

The existing [Agent-Assisted Research Idea Refinement specification](../../specs/003-agent-assisted-research-intake/spec.md) contains more detailed behavior and safety constraints. Its exact applicability to the product-level AI path—including file sharing, link retrieval, and whether an agent may retain a “not worth pursuing” outcome—must be confirmed as described in [Open questions](#11-open-questions).

### 5.3 Mandatory from the beginning: localization-ready architecture

Release 1 work must preserve the ability to support Persian and English, including RTL and LTR layouts, without requiring every feature to have complete translations in this release.

**Observable baseline:**

- Language and layout direction are presentation concerns and are not embedded into domain meaning or persisted research artifacts.
- New interface work does not assume that text, navigation, controls, or layout are LTR-only.
- A representative Release 1 workflow can render in both LTR and RTL direction without changing its domain records or workflow behavior.
- Full translated content, translation of user-authored research, and a user-facing language switch across every page are not Release 1 completion requirements.

These are scope-level constraints. The architecture and UI specifications should determine the concrete implementation approach.

## 6. In-scope research capabilities

### 6.1 Research questions

Researchers can create and retrieve research questions. A question identifies what is to be investigated; it is not itself a hypothesis, conclusion, or strategy.

### 6.2 Observations and hypotheses

Researchers can record observations and formulate hypotheses as distinct, linked concepts. Hypotheses state testable propositions; the researcher retains responsibility for their interpretation and status.

### 6.3 Datasets and provenance

Researchers can register a dataset manually or refer to an external dataset. The record preserves provenance sufficient to identify the dataset used by an experiment. Release 1 does not automatically acquire or refresh market data.

### 6.4 Experiments and results

Researchers can define an experiment and record its actual execution and results manually, including work performed in an external tool. Certus is not required to execute the experiment.

### 6.5 Evidence and research decisions

Researchers can link evidence to the relevant research and record a decision and its rationale. Rejected, inconclusive, and “needs more evidence” outcomes remain part of the history.

### 6.6 Strategy candidates and versions

Researchers can record candidate strategies and versions linked to the research that supports them. Release 1 does not promote or deploy a candidate into a paper or live environment.

### 6.7 Basic research-history navigation

Researchers can list records and follow their links through the research lifecycle. This is basic listing and navigation, not advanced search or natural-language retrieval.

## 7. Explicit exclusions

Release 1 does not require:

- Automatic market-data acquisition, provider integration, or automatic dataset updates.
- An internal backtesting engine or automated experiment execution.
- Strategy deployment, paper trading, live trading, or paper/live monitoring.
- Autonomous research, autonomous conclusions, autonomous strategy decisions, or autonomous capital allocation.
- Multi-agent orchestration or a general-purpose agent runtime.
- Advanced full-text search, semantic/vector search, or natural-language research retrieval.
- A separate Research Project container.
- Multi-user tenancy, hosted team collaboration, or a new identity platform.
- Complete English/Persian translation of every Release 1 feature.
- Automatic translation of user-authored research content.
- Additional asset classes beyond the initial Forex focus.

These exclusions define the Release 1 boundary; they do not by themselves prohibit a later product decision to add such capabilities.

## 8. Measurable completion criteria

### 8.1 Manual workflow completion

The manual research workflow is complete and independently usable when all of the following can be demonstrated in the single-researcher operating model:

1. A researcher enters a formulated question and can retrieve it after leaving and restarting the application.
2. The researcher records an observation and a distinct hypothesis, with links sufficient to show how they relate to the question.
3. The researcher registers or references a dataset and can identify its provenance from the experiment that uses it.
4. The researcher creates an experiment plan and manually records its execution and results without Certus running the experiment.
5. The researcher links evidence to the experiment or hypothesis and records a human decision and rationale.
6. The researcher creates or updates a strategy candidate/version and can navigate from it back to its supporting research.
7. The researcher can list and navigate the linked history, and rejected and inconclusive results are not omitted from that history.
8. The end-to-end workflow remains usable when AI assistance is unavailable; no AI-generated content is required to create or progress research records.
9. The workflow does not automatically acquire market data, run a backtest, deploy a strategy, or make a research or strategy decision.

### 8.2 AI-assisted refinement acceptance (when implemented)

These criteria apply when the AI-assisted refinement capability is implemented. They are not Release 1 completion criteria:

1. A researcher can submit each approved raw input category—idea, observation, question, or link—and receive a research-question draft for review.
2. The researcher can accept or reject the draft before it becomes a persisted research question.
3. The AI path does not alter or bypass the manual workflow.
4. Provider or formulation failures are visible and do not appear as successful completion.

Detailed input limits, supported link handling, provider disclosure, source trust boundaries, and artifact persistence behavior are governed by the approved AI feature specification, once its Release 1 applicability is confirmed.

### 8.3 Localization-readiness acceptance

Before Release 1 is complete, an architecture/UI review confirms the localization-ready baseline in §5.3, and a representative workflow can render in LTR and RTL direction without domain-data changes or broken workflow behavior. This does not require complete bilingual page content.

### 8.4 Release 1 completion

Release 1 is complete when:

1. All manual workflow completion criteria in §8.1 are satisfied.
2. The localization-ready architectural baseline in §8.3 is satisfied.

Completion does **not** require the AI-assisted refinement capability or criteria in §8.2. The manual workflow may be declared complete and Release 1 must not be delayed because AI-assisted refinement is incomplete.

**Priority clarification:** AI-assisted refinement remains a high-priority product capability. Its exclusion from the Release 1 completion gate does not make it low priority or distant future. It may be delivered incrementally during Release 1 or scheduled after Release 1 while retaining high priority.

## 9. Delivery and prioritization guidance

1. Establish the localization-ready architectural baseline before or alongside new UI work.
2. Deliver the manual workflow in small, end-to-end increments, keeping it independently usable.
3. Keep AI-assisted refinement high priority in the product roadmap and backlog. Where feasible, begin delivery early and incrementally, during or after the manual workflow. Do not make manual research or Release 1 completion depend on a provider, agent runtime, or AI-generated content.
4. Keep dataset acquisition and experiment execution manual. Use external tools only as researcher-controlled tools; record their outputs in Certus.
5. Defer deployment, monitoring, and operational feedback until a separate product decision establishes their scope and safeguards.

These are sequencing recommendations, not estimates or deadlines.

## 10. Relationship to other product documents

This section defines the intended roles of the product documents. The Epic Roadmap, MVP Scope, and Feature Map must be reconciled with this approved Release 1 scope.

| Document | Intended relationship after approval |
|---|---|
| [Product Vision](./vision.md) | Remains the long-term purpose, target-user, and strategic-direction document. It may describe capabilities beyond Release 1; it does not override this release boundary. |
| [Product Principles](./principles.md) | Remains the decision framework for evidence, human oversight, simplicity, and progressive autonomy. Release 1 features should conform to these principles. |
| [Capabilities](./capabilities.md) | Remains the high-level target capability map. Capability presence or phase labels do not imply Release 1 commitment unless reflected in this scope. |
| [Epic Roadmap](./epic-roadmap.md) | Should be reconciled to this scope and then describe sequencing across Release 1 and later releases. It must not silently expand Release 1. AI-assisted refinement should remain high priority even if its full delivery is scheduled after Release 1. |
| [MVP Scope](./mvp-scope.md) | Should be reconciled with this document or clearly marked as superseded/retained for historical context after owner decision. Its current monitoring and AI scope must not be assumed to override this Release 1 boundary. |
| [Feature Map](./feature-map.md) | Should be updated as a derived feature landscape consistent with this scope and the approved roadmap. Its phase assignments should not independently redefine Release 1. |
| [Product Domain Model](./domain-model.md) | Remains a conceptual domain reference. It should distinguish the complete lifecycle from capabilities required in Release 1. |
| [Feature specifications](../../specs/) | Define detailed, testable behavior for individual capabilities within this scope. A feature specification does not, by itself, authorize expanding the Release 1 boundary. |

## 11. Open questions

The following details are not fully determined by the approved decisions and should be resolved in the relevant feature specifications or by the product owner:

1. **Deployment location:** The Epic Roadmap and Research Question specification assume local/single deployment. Is local-only required for Release 1, or may a single-user hosted deployment also be supported?
2. **AI input handling:** Does a provided link mean the agent may fetch and process its contents, or is the link itself only context? Are user-provided files part of the Release 1 AI path? The existing AI specification includes files and URL retrieval, while the approved Release 1 decision names ideas, observations, questions, and links.
3. **AI outcome and persistence:** Must AI always produce a question draft, or may it recommend that an idea not be pursued? May the researcher edit a draft before approval? Existing Spec 003 includes a retained “not worth pursuing” outcome and individually approved artifacts; confirm whether these details remain in this Release 1 capability.
4. **Minimum provenance:** Which fields are sufficient to identify an external dataset and its version or revision?
5. **Experiment record:** What minimum execution, result, configuration, and attachment/reference fields are required for useful traceability?
6. **Decision vocabulary:** Which research-decision outcomes are required beyond preserving accepted, rejected, and inconclusive work?
7. **Strategy versions:** What distinguishes a new version from an edit, and what minimum strategy definition must be captured?
8. **Basic navigation:** Which links and list views constitute “basic listing and navigation,” without becoming advanced search?
9. **Localization readiness:** Which representative page or workflow is used to demonstrate RTL/LTR readiness, and what rendering checks are required?
10. **AI delivery sequencing:** Which early increment of AI-assisted refinement should be delivered first, and what evidence should guide whether remaining work proceeds during Release 1 or after it? Its high priority is approved; this question concerns sequencing, not whether it is a Release 1 completion gate.

## 12. Approval

- **Status:** Approved
- **Approved by:** Product Owner
- **Approval date:** 2026-12-02

This document is the authoritative source for Certus Release 1 scope, inclusion, exclusions, and completion criteria.

The Epic Roadmap, MVP Scope, and Feature Map must be reconciled with this document before Release 1 backlog planning and implementation.