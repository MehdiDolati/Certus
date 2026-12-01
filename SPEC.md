# Certus — Specification Index

This project follows **spec-driven development**. Individual specs live in the `specs/` directory.

## Quick Links

| Spec | Location | Description |
|------|----------|-------------|
| [Portfolio Entity](specs/domain/portfolio.md) | `specs/domain/` | Portfolio entity rules, invariants, status values |
| [Strategy Entity](specs/domain/strategy.md) | `specs/domain/` | Strategy entity rules, weight constraints |
| [Trade & PerformanceSnapshot](specs/domain/trading.md) | `specs/domain/` | Trade lifecycle, PnL calculation, snapshots |
| [Create and View a Research Question](specs/002-research-question/spec.md) | `specs/002-research-question/` | Human-authored question capture, persistence, listing, and detail view |
| [Agent-Assisted Research Idea Refinement](specs/003-agent-assisted-research-intake/spec.md) | `specs/003-agent-assisted-research-intake/` | Formulate Question / Observation drafts for individual human approval |
| [Portfolio Dashboard](specs/features/portfolio-dashboard.md) | `specs/features/` | Dashboard page: KPIs, table, filters, sorting |
| [Portfolio Detail](specs/features/portfolio-detail.md) | `specs/features/` | Detail report: charts, strategies, trade log |
| [Clean Architecture](specs/architecture/clean-architecture.md) | `specs/architecture/` | Layer rules, dependency constraints, NetArchTest |
| [Module Boundaries](specs/architecture/module-boundaries.md) | `specs/architecture/` | Module isolation, future extraction |
| [Domain Architecture](specs/architecture/domain-architecture.md) | `specs/architecture/` | 7 bounded contexts, aggregate roots, domain events |
| [Platform Integration](specs/features/platform-integration.md) | `specs/features/` | Plugin architecture, file-based data import, MT4 EA integration |
| [Dashboard Real Data](specs/features/dashboard-real-data.md) | `specs/features/` | Wire UI to real DB data, Home overview, Platform page |
| [Local Development Startup](specs/features/local-development-startup.md) | `specs/features/` | Automatically start Docker Desktop and local SQL Server for Development runs |
| [MetaTrader 4 Expert Advisor](specs/features/mt4-expert-advisor.md) | `specs/features/` | MQ4 EA for strategy data collection and file output |
| [Trade Execution](specs/features/trade-execution.md) | `specs/features/` | Trade lifecycle, order management, PnL calculation |
| [Evaluation & Feedback](specs/features/evaluation-feedback.md) | `specs/features/` | Performance reports, benchmarking, strategy scoring |
| [Agent Coordination](specs/features/agent-coordination.md) | `specs/features/` | Task management, agent health, coordination cycles |
| [Market Data](specs/features/market-data.md) | `specs/features/` | Price data, signals, technical indicators |
| [Backtesting](specs/features/backtesting.md) | `specs/features/` | Strategy simulation, backtest results |
| [Risk Management](specs/features/risk-management.md) | `specs/features/` | Risk limits, capital allocation, risk assessment |

## Workflow

1. Read the relevant spec before implementing a feature
2. Write tests based on acceptance criteria
3. Implement to make tests pass
4. Update the spec if requirements change

See `specs/README.md` for the full spec-driven development workflow.
