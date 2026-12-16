# PayerLens

**Claims, prior-authorization and provider-network analytics for a Medicare Advantage-style health plan**, built on .NET 10, Python 3.12 (FastAPI, PySpark), MongoDB Atlas, Databricks (Delta Lake medallion pipeline) and Neo4j, with an LLM investigator assistant that is evaluated, traced and exposed over MCP.

> PayerLens is a portfolio project. It is modeled on a Medicare Advantage payer domain using **100 % synthetic data** (Synthea + a deterministic generator). It is not affiliated with, endorsed by, or representative of any health plan. No PHI is used or stored anywhere in this project.

| | |
|---|---|
| **Status** | Design complete, implementation starting (see [Project status](#6-project-status)) |
| **Docs** | Architecture, data model, API spec, test strategy, environment setup and evaluation docs are added under `docs/` as the build reaches each area |
| **License** | MIT (code) · Synthea output is public-domain synthetic data |

---

## 1. The problem

A Medicare Advantage plan adjudicates millions of professional, institutional and pharmacy claims a year. Three teams need very different views of the same data:

| Persona | Question they ask | Why a single relational store struggles |
|---|---|---|
| **Payer analyst** | "Which providers drive per-member-per-month (PMPM) cost, and how is that trending?" | Needs batch aggregation across the full claim history, re-computed nightly, with lineage and data-quality gates. |
| **Care manager** | "Which of my members have open care gaps, and which open prior auths are about to miss their 72-hour / 7-day decision deadline?" | Needs low-latency, document-shaped reads of a member's full claim + auth record, with an index-backed "as of" deadline scan. |
| **SIU investigator** (Special Investigations Unit) | "Which providers refer to each other in closed loops, or share an unusual number of members — and how often is that signal wrong?" | Needs multi-hop graph traversal (referral rings, shared-patient networks) that SQL joins handle poorly, plus a labeled benchmark so precision/recall are known. |
| **Compliance / PA operations** | "What are our CMS-0057-F prior-authorization metrics per contract for last year?" | Needs an auditable, re-runnable annual aggregation over the full PA history with documented definitions. |

PayerLens serves all of them with a polyglot design: **MongoDB** for operational claim and prior-auth documents, **Databricks + Delta Lake** for the analytical (bronze → silver → gold) pipeline, and **Neo4j** for the provider-network graph, fronted by two services split by consumer: a **.NET 10 Minimal API** for operational reads and writes and the graph, and **PayerLens Insights**, a **Python FastAPI** service for the lakehouse analytics and the fraud-detector evaluation. Both share one set of contracts (Cypher catalog, JSON Schemas, test fixtures).

Three things make it more than a tour of three databases:

- **CMS-0057-F prior-authorization metrics.** The CMS Interoperability and Prior Authorization final rule requires impacted payers, including Medicare Advantage organizations, to decide expedited PAs within 72 hours and standard PAs within 7 calendar days (from 2026-01-01) and to publish PA metrics annually by March 31, per MA contract, excluding drugs (42 CFR 422.122(c)). PayerLens generates PA timestamps deterministically, computes the regulation's metric set in a gold table (`pa_cms0057_metrics_by_contract_year`), lists timeliness breaches, and serves an "as of" at-risk list for care managers. It is a demonstration over synthetic data with the open interpretation questions marked `[VERIFY]` in Data model §4.3; it is not a compliance filing.
- **A measured fraud detector.** The Seeder injects labeled referral-ring and shared-member scenarios (including rings hidden in high-volume legitimate traffic and benign look-alikes that must not flag), and a Python evaluator (`payerlens_insights.fwa`) scores the Cypher catalog for precision, recall and F1 per threshold. The scorecard is in §2.1.
- **An evaluated investigator assistant.** An investigator asks a graph question in plain English; a model picks one of the read-only catalog queries and fills its parameters (it never writes Cypher), Insights runs it, and the answer cites only providers and members in the result. It is measured against a versioned question set with a held-out split and a no-model baseline, with cost and latency per question, traced call by call, and the same catalog tools are exposed over MCP (Evaluation doc, Architecture ADR-14). After `v0.1.0`, if time allows, it gains a search over public policy documents, measured with recall and MRR one factor at a time; multi-step answers that combine a policy lookup with a graph query; and case proposals that an investigator approves on the exact payload before anything is written, exactly once (Architecture ADR-15, ADR-16).

## 2. What this project demonstrates

| Capability | Where to look |
|---|---|
| Document modeling (embed vs reference), compound indexes, aggregation pipelines with the MongoDB C# driver 3.x | `src/PayerLens.Infrastructure/Mongo`, DATA_MODEL.md §3 |
| Medallion pipeline in PySpark on Databricks: bronze ingest → silver conformance → gold marts as pure functions in the `payerlens_pipeline` package (thin notebooks call them), unit-tested on a local SparkSession, scheduled with Lakeflow Jobs, with data-quality checks | `databricks/`, DATA_MODEL.md §4 |
| Graph model + Cypher for referral rings, shared-member networks and out-of-network leakage, queried from .NET with the official Neo4j driver; one Cypher catalog in `contracts/cypher/` read by both stacks | `src/PayerLens.Infrastructure/Graph`, `contracts/cypher/`, DATA_MODEL.md §5 |
| CMS-0057-F PA compliance metrics: deterministic PA generator, one domain deadline function (inclusive 72 h / 7-day boundary), silver DQ, gold contract-year metrics + breach table, Analyst and CareManager endpoints with fixture-pinned expected values | `src/PayerLens.Domain/PriorAuth`, `databricks/src/payerlens_pipeline/cms0057.py`, `insights/`, Data model §4.3, API spec §2.1, API spec §2.5 |
| Measured fraud detection: labeled scenario injector in .NET (rings, hidden rings, benign look-alikes, shared-member pairs), Python evaluator with precision/recall/F1 per threshold, scorecard in CI and below | `src/PayerLens.Seeder/Fwa`, `insights/src/payerlens_insights/fwa`, Data model §1.3, Architecture ADR-10 |
| Python read API over the lakehouse: FastAPI + Pydantic v2 service reading Databricks gold through the SQL connector, with an async PyMongo snapshot fallback, lifespan-managed clients and the same envelope and ProblemDetails as the .NET API | `insights/`, API spec §2.5, Architecture ADR-11 |
| One contract for two stacks: Cypher catalog, JSON Schemas (envelope, ProblemDetails, FWA labels) and fixture expectations defined once and validated by both test suites | `contracts/`, Architecture ADR-12 |
| Investigator assistant in Python: model selects an allow-listed catalog query (no generated Cypher), parameters validated with the REST bounds, read-only execution, cited answers; explicit timeouts, retries, fallback model, degraded answers and a spend cap; OpenTelemetry spans for model and tool calls; the same tools over MCP; evaluated on a held-out question set against a no-model baseline with cost and latency per question, replayed in CI on every push | `insights/src/payerlens_insights/assistant`, `insights/evals/assistant/`, EVALUATION.md, Architecture ADR-14 |
| Policy retrieval, multi-step agent and human approval (planned after `v0.1.0`, if time allows): public US-government policy documents ingested with provenance (document, section or table, effective date) and a recorded license basis; two chunking strategies; lexical, dense (local embeddings) and hybrid search in Atlas, compared one factor at a time with recall@5, MRR@10 and nDCG@10; a plan-then-act agent with a step budget over the catalog tools and policy search; case proposals approved by an investigator on the payload's hash, executed exactly once with an outbox and replay | `insights/src/payerlens_insights/retrieval`, `insights/src/payerlens_insights/actions`, EVALUATION.md §6.1–6.2, Architecture ADR-15, ADR-16 |
| Engineering practices: TDD with xUnit v3 and pytest, Testcontainers integration tests in both stacks, ruff + mypy gates, GitHub Actions CI with a `dotnet` and a `python` job, OpenAPI 3.1 (Scalar, FastAPI), RFC 9457 ProblemDetails, health checks, no secrets in git | TEST_STRATEGY.md |

### 2.1 Fraud-detector scorecard

Produced by `uv run python -m payerlens_insights.fwa evaluate --labels ./export/<batchId>/fwa_labels.json` against the loaded graph; the fixture version of the same table is asserted in CI (the Python benchmark test against a testcontainers Neo4j). Numbers in `[brackets]` are filled from the real 500-patient run at milestone S4 and must not be published as placeholders. Organic (unlabeled) hits count as false positives, so the full-dataset precision can be lower than the fixture's; that is the measurement, not a defect.

| Query | Threshold | Labeled positives | TP | FP | FN | Precision | Recall | F1 | Fixture expectation |
|---|---|---|---|---|---|---|---|---|---|
| Referral rings (2- and 3-cycles) | `minCount=2` | 4 (R1–R4) | `[ ]` | `[ ]` | `[ ]` | `[ ]` | `[ ]` | `[ ]` | 0.67 / 1.00 / 0.80 (B1, B4 flagged) |
| Referral rings | `minCount=3` (default) | 4 | `[ ]` | `[ ]` | `[ ]` | `[ ]` | `[ ]` | `[ ]` | 1.00 / 1.00 / 1.00 |
| Referral rings | `minCount=5` | 4 | `[ ]` | `[ ]` | `[ ]` | `[ ]` | `[ ]` | `[ ]` | 1.00 / 0.75 / 0.86 (R4 missed) |
| Shared-member pairs | `minShared=3` | 1 (S1) | `[ ]` | `[ ]` | `[ ]` | `[ ]` | `[ ]` | `[ ]` | 0.50 / 1.00 / 0.67 (B6 flagged) |
| Shared-member pairs | `minShared=5` (default) | 1 | `[ ]` | `[ ]` | `[ ]` | `[ ]` | `[ ]` | `[ ]` | 1.00 / 1.00 / 1.00 |
| Shared-member pairs | `minShared=8` | 1 | `[ ]` | `[ ]` | `[ ]` | `[ ]` | `[ ]` | `[ ]` | 1.00 / 1.00 / 1.00 |

Scenarios (details in Data model §1.3): `R1` obvious 2-cycle (12/12), `R2` 3-cycle (7/9/8), `R3` 3-cycle hidden inside three high-volume providers' legitimate traffic (5/6/5, < 15 % of their referrals), `R4` 2-cycle just above threshold (4/4); benign look-alikes `B1` reciprocal PCP↔cardiology pair below threshold (2/2), `B2` one-way high-volume PCP→orthopedics flow (40/0), `B3` open chain A→B→C with no closing edge, `B4` lopsided pair (10/2); `S1` collusive-looking out-of-network pair sharing 15 members; `B5` same-specialty pair sharing 12 (excluded by design), `B6` PCP/specialist sharing 4.

**Threshold-tuning note.** `minCount` is a precision/recall dial, not a constant: at 2 the detector catches everything but flags ordinary reciprocal pairs (`B1`) and lopsided pairs (`B4`); at 5 it is clean but misses low-count rings (`R4`), which is exactly how a real ring would evade it. The default of 3 is the fixture's best F1; on the full dataset the committed table shows where organic reciprocal referrals push it. For an SIU, a false positive costs an investigator-hour; a false negative costs undetected leakage, so the default leans toward recall and the API exposes the threshold so investigators choose per case.

### 2.2 CMS-0057-F note

Verified from the CMS fact sheet and 42 CFR 422.122 (links in §10): decision timeframes 72 h expedited / 7 calendar days standard from 2026-01-01; annual public reporting by March 31 at the MA contract level, first report (CY2025 data) due 2026-03-31; drugs excluded; FHIR Prior Authorization API due 2027-01-01 (out of scope). The metric columns map one-to-one to the nine data elements of §422.122(c). Project interpretations (percentage denominators = PAs decided in the year; boundary inclusive, so a decision at exactly 72:00:00 is compliant; "7 calendar days" = 168 h UTC; extension = +14 days) are documented in Data model §4.3 and marked `[VERIFY]` where CMS guidance was not checked. No real payer's data or reports are involved.

## 3. Architecture

```mermaid
flowchart LR
    subgraph SYNTH["Synthetic data"]
        SY["Synthea v4.0.0<br/>CSV export"]
    end

    subgraph Seeder[".NET 10 Seeder (console)"]
        SD["Transform CSV →<br/>claims / members / providers /<br/>prior auths (CMS-0057-F fields) +<br/>labeled FWA scenarios"]
    end

    subgraph Mongo["MongoDB Atlas Free (MongoDB 8.0)"]
        M1[("members")]
        M2[("providers")]
        M3[("claims")]
        M4[("prior_authorizations")]
        M5[("analytics_snapshots")]
    end

    subgraph DBX["Databricks Free Edition (serverless)"]
        V[/"UC Volume<br/>payerlens_raw"/]
        B[("bronze")]
        S[("silver")]
        G[("gold")]
        J{{"Lakeflow Job nightly<br/>payerlens_pipeline (PySpark)"}}
    end

    subgraph Neo4j["Neo4j AuraDB Free"]
        N[("Provider · Member · Organization<br/>REFERRED · TREATED_BY · WORKS_AT")]
    end

    subgraph API["PayerLens.Api (.NET 10 Minimal API)"]
        E1[/"members, claims, providers,<br/>prior-authorizations/at-risk"/]
        E2[/"analytics<br/>(Mongo aggregations)"/]
        E3[/"graph"/]
        O["OpenAPI 3.1 + Scalar"]
    end

    subgraph INS["PayerLens Insights (Python 3.12 FastAPI)"]
        I1[/"analytics: pmpm, care-gaps,<br/>provider monthly,<br/>prior-auth/cms0057, breaches"/]
        EV["fwa evaluator CLI (Python)<br/>precision / recall / F1"]
        AS["investigator assistant + MCP server<br/>catalog tools · evals · tracing<br/>+ policy search · approvals (after v0.1.0)"]
        IO["OpenAPI 3.1"]
    end

    LLM["LLM provider API<br/>(chosen at build time)"]
    PD["Public policy documents<br/>(eCFR, Federal Register, CMS, OIG)"]

    CT[["contracts/<br/>cypher · tool manifest · schemas · fixtures"]]

    SY --> SD
    SD -->|"MongoDB.Driver 3.13 (incl. gold snapshot import)"| Mongo
    SD -->|"JSON Lines export"| V
    SD -->|"Neo4j.Driver 6.4 batched MERGE"| N
    V --> B --> S --> G
    J -. "orchestrates" .-> B
    J -.-> S
    J -.-> G
    Mongo --> E1
    Mongo --> E2
    G -->|"databricks-sql-connector"| I1
    M5 -->|"snapshot fallback (async PyMongo)"| I1
    N --> E3
    N -->|"neo4j async driver, READ"| EV
    N -->|"READ, catalog queries only"| AS
    AS -->|"HTTPS: select query, write cited answer"| LLM
    PD -->|"fetch with checksum, ingest"| AS
    AS -->|"own database: policy chunks,<br/>proposals, cases"| Mongo
    CT -.-> API
    CT -.-> INS
```

Data flows one way (Mongo → Databricks → Neo4j) so each store has a single writer, and Insights only reads; see Architecture ADR-05 and ADR-11 for why. After `v0.1.0`, Insights also becomes the only writer of its own collections (policy chunks, case proposals, cases), kept in a separate database, so every collection still has one writer (Architecture ADR-05).

## 4. Tech stack (verified on 2026-10-26)

Rows marked *(verified 2026-12-02)* were added or re-checked for the Python service on that date; the rest were verified on 2026-10-26. Python packages are pinned in `uv.lock` at build time; only `pyspark` carries a range.

| Layer | Technology | Version | Notes |
|---|---|---|---|
| Runtime / language | .NET 10 (LTS) · C# 14 | Runtime 10.0.14 · SDK 10.0.403 | LTS, supported until Nov 2028. 10.0.14 was an out-of-band security release on 2026-10-25. |
| Web | ASP.NET Core Minimal APIs · `Microsoft.AspNetCore.OpenApi` · `Microsoft.Extensions.Validation` | 10.0.x (ships with the SDK) | OpenAPI 3.1 is the .NET 10 default; built-in `AddValidation()` for DataAnnotations on records. |
| API reference UI | `Scalar.AspNetCore` | 2.18.3 | Serves `/scalar` from `/openapi/v1.json`. |
| Document DB | MongoDB Atlas **Free cluster** (formerly M0) · `MongoDB.Driver` | MongoDB 8.0 · driver 3.13.0 | 512 MB, 500 connections, 100 ops/s, 10 GB/week in+out, 50-stage pipeline cap, `allowDiskUse` ignored. |
| Lakehouse | Databricks **Free Edition** (serverless only) · PySpark · Delta Lake · Lakeflow Jobs | Serverless environment v5 (Python 3.12.3) | Non-commercial use only; 5 concurrent job tasks; one 2X-Small SQL warehouse; outbound internet restricted to trusted domains; Maven/JAR libs not supported in notebooks. |
| Graph DB | Neo4j **AuraDB Free** · `Neo4j.Driver` | Aura calendar-versioned Neo4j (Cypher 5 default on existing orgs; Cypher 25 default for orgs created since 2026.02) · driver 6.4.0 | 200 k nodes / 400 k relationships / 1 GB; auto-pauses after 72 h of inactivity; **deleted after 30 days paused**. APOC Core subset pre-installed. |
| Synthetic data | Synthea | v4.0.0 (2026-03-05) | Requires JDK 17+ (LTS 17 or 25 recommended). CSV export enabled with `--exporter.csv.export=true`. |
| Testing | `xunit.v3` · Microsoft Testing Platform v2 · `Testcontainers.MongoDb` · `Testcontainers.Neo4j` · `Testcontainers.XunitV3` · `Microsoft.Testing.Extensions.CodeCoverage` | xunit.v3 4.0.2 · Testcontainers 4.16.0 | .NET 10 SDK runs MTP via `global.json` `"test": {"runner": "Microsoft.Testing.Platform"}`; coverage via `dotnet test --coverage --coverage-output-format cobertura`. |
| Python runtime *(verified 2026-12-02)* | Python 3.12 · uv workspace (one lockfile) | uv 0.13.12 | Python 3.12 matches Databricks serverless environment v5 (Python 3.12.3). |
| Python web *(verified 2026-12-02)* | FastAPI · Pydantic v2 · pydantic-settings | FastAPI 0.165.0 · pydantic 2.14.4 · pydantic-settings 2.16.3 | FastAPI emits OpenAPI 3.1.0; clients created in the `@asynccontextmanager` lifespan; settings from env / git-ignored `.env` (env wins). FastAPI 0.165 and pydantic-settings 2.16 need Python ≥ 3.11. |
| Python data access *(verified 2026-12-02)* | `databricks-sql-connector` · `pymongo` (`AsyncMongoClient`) · `neo4j` (`AsyncGraphDatabase`) | 4.10.0 · 4.20.2 · 6.4.1 | The SQL connector is synchronous: plain `def` routes or `run_in_threadpool`; named `:param` markers need a warehouse on DBR ≥ 14.2. PyMongo's async API is GA since 4.13 (Motor is deprecated). |
| Local Spark *(verified 2026-12-02)* | `pyspark` (local SparkSession for tests) | `>=4.1.4,<4.2` | Matches the Spark 4.1 client API behind serverless environment v5 (Databricks Connect 18). JDK 17. Built-in `pyspark.testing.assertDataFrameEqual`. No official `winutils` for Spark 4.1's Hadoop 3.4.2, so Windows runs in-memory tests only. |
| Python testing and quality *(verified 2026-12-02)* | `pytest` · `pytest-cov` · `httpx` · `asgi-lifespan` · `testcontainers[neo4j]` · `jsonschema` · `ruff` · `mypy` | 9.2.0 · 7.1.0 · 0.29.0 · 2.1.0 · 4.15.0 · 4.26.0 · 0.17.6 · 2.4.1 | Neo4j container imported from `testcontainers.community.neo4j`; `jsonschema` validates JSON Schema 2020-12; mypy strict on `src/`. |
| Contract tests (.NET) *(verified 2026-12-02)* | `JsonSchema.Net` | 9.7.1 | Defaults to a newer dialect, so every schema sets `"$schema"` to 2020-12 explicitly. |
| Investigator assistant *(checked 2026-12-09)* | LLM provider SDK · `mcp` (official MCP Python SDK) · OpenTelemetry SDK | provider and versions pinned at build time `[VERIFY]` · `mcp` 2.x | `mcp` v2 is the stable line: `MCPServer` (renamed from `FastMCP`), `@mcp.tool()`, stdio transport by default, Python 3.11+. Span names follow the OpenTelemetry GenAI semantic conventions, which are at Development stability. Timeout and retries are set explicitly, never left at SDK defaults. |
| Policy retrieval *(checked 2026-12-09; planned after `v0.1.0`)* | Atlas Search + Atlas Vector Search · `$rankFusion` · `fastembed` · `mongodb/mongodb-atlas-local` | `fastembed` version pinned at build time `[VERIFY]` | The Atlas Free cluster allows 3 search indexes (2 used). `$rankFusion` needs MongoDB 8.0+; whether it runs on the Free cluster is checked in a short spike, with reciprocal-rank fusion in Python as the fallback. `fastembed`'s default model is `BAAI/bge-small-en-v1.5` (384 dimensions, ONNX, runs locally). The atlas-local Docker image includes both search types, so CI tests retrieval without a cloud account. |
| Pipeline deployment *(verified 2026-12-02)* | Declarative Automation Bundles (formerly Databricks Asset Bundles) · Databricks CLI | CLI v1.29.0 | Free Edition support is not documented either way `[VERIFY]`: a 15-min spike decides; fallback = wheel uploaded to the UC volume, installed in the notebooks, job created in the UI and exported. |
| CI | GitHub Actions · `actions/checkout` · `actions/setup-dotnet` · `actions/setup-python` · `astral-sh/setup-uv` | checkout v7 · setup-dotnet v6 · setup-python v7 · setup-uv v10 *(the last two verified 2026-12-02)* | Docker is available on `ubuntu-latest` for Testcontainers. One workflow, a `dotnet` job and a `python` job; both required. |
| Local tooling | Docker Desktop · VS 2026 (18.11.2) or VS Code + C# Dev Kit · MongoDB Compass (its built-in shell replaces a separate `mongosh`) · Databricks CLI (installed when the pipeline work starts) · MongoDB Database Tools (optional, `mongoimport` 100.19.1) | current stable | VS 2022 does **not** target .NET 10; use VS 2026 or VS Code. |

## 5. Quick start

Full step-by-step instructions, including account creation for each free tier, are in ENV_SETUP.md. The short version:

```powershell
# 1. Prerequisites: .NET SDK 10.0.4xx, Docker Desktop, JDK 17, Git, uv (Python 3.12 via `uv python install 3.12`)
dotnet --version        # expect 10.0.4xx
uv --version

# 2. Clone and restore
git clone https://github.com/<you>/payerlens.git
cd payerlens
dotnet restore
uv sync                 # Python workspace (databricks + insights), one lockfile

# 3. Store secrets locally (never in git)
dotnet user-secrets set "Mongo:ConnectionString" "mongodb+srv://<user>:<pwd>@<cluster>.mongodb.net/?retryWrites=true&w=majority" --project src/PayerLens.Api
dotnet user-secrets set "Neo4j:Uri" "neo4j+s://<id>.databases.neo4j.io" --project src/PayerLens.Api
dotnet user-secrets set "Neo4j:Password" "<password>" --project src/PayerLens.Api
# Insights reads insights/.env (git-ignored). Names only; values from ENV_SETUP.md:
#   ANALYTICS_SOURCE (databricks | mongo), DATABRICKS_SERVER_HOSTNAME, DATABRICKS_HTTP_PATH, DATABRICKS_SQL_TOKEN,
#   MONGO_CONNECTION_STRING, MONGO_DATABASE, NEO4J_URI, NEO4J_USERNAME, NEO4J_PASSWORD, NEO4J_DATABASE,
#   plus the LLM provider and assistant JWT settings (names fixed when the provider is chosen; ENV_SETUP.md §9.1)

# 4. Generate synthetic data (Synthea v4.0.0 cloned into tools\synthea, ENV_SETUP.md §6) and seed MongoDB + Neo4j
#    Seed, clinician seed, reference date and end date are all pinned, so every run produces the same people
cd tools\synthea; .\gradlew.bat run --args="-p 500 -s 42 -cs 42 -r 20261201 -e 20261201 --exporter.csv.export=true --exporter.fhir.export=false Kentucky"; cd ..\..
dotnet run --project src/PayerLens.Seeder -- --input ./tools/synthea/output/csv --target mongo,graph,export

# 5. Run both services and open the docs (ports are configuration)
dotnet run --project src/PayerLens.Api                                  # terminal 1 (repo root)
# https://localhost:7xxx/scalar
cd insights; uv run uvicorn payerlens_insights.main:app --port 8001     # terminal 2 (reads insights/.env)
# http://localhost:8001/docs

# 6. Run the tests (unit + Testcontainers integration; Docker must be running)
dotnet test --coverage --coverage-output-format cobertura
uv run pytest -m "not io"      # on Windows; file-writing Spark tests run in CI or WSL2

# 7. Score the fraud detector against the labeled scenarios (prints the §2.1 table)
uv run python -m payerlens_insights.fwa evaluate --labels ./export/<batchId>/fwa_labels.json

# 8. Investigator assistant: the replay evaluation runs inside the Insights tests (no keys needed);
#    live runs and the MCP client setup are described in EVALUATION.md
#    (policy retrieval and case approval are added after v0.1.0; local search setup in ENV_SETUP.md §9.2a)
```

The Databricks pipeline is set up once through the Databricks UI/CLI (upload the exported JSON Lines files to a Unity Catalog volume, ship the `payerlens_pipeline` wheel as a bundle or, if bundles do not work on Free Edition, upload it to the volume, import the three thin notebooks, create the scheduled job); see ENV_SETUP.md §4.

## 6. Project status

Milestones, checked off as they complete. Build order: S1, S2, S4, S6, S3, S5, then S7 and S8 after `v0.1.0` if time allows.

- [ ] **S1** Solution scaffold, domain records (incl. `PaDeadline`), Mongo repositories + indexes, Synthea seeder with deterministic CMS-0057-F PA generator, first 3 endpoints, unit tests, CI skeleton
- [ ] **S2** Aggregation endpoints (top-cost providers, denial rates, top diagnoses), at-risk prior-auth list with `asOf`, pagination, validation, ProblemDetails, OpenAPI + Scalar, Testcontainers Mongo tests
- [ ] **S3** Databricks: volume upload, `payerlens_pipeline` package with test-first pure transform and DQ functions on a local SparkSession, thin bronze/silver/gold notebooks (claims, members, providers, prior auths), data-quality checks incl. PA checks, CMS-0057-F contract-year metrics + breach marts tested against the shared fixture, bundle spike then deploy (bundle or wheel fallback), scheduled Lakeflow Job, gold export
- [ ] **S4** Python workspace (uv, ruff, mypy, pytest, CI `python` job) · Neo4j: graph load, constraints, referral-ring / shared-member / leakage Cypher in `contracts/cypher/`, graph endpoints, labeled FWA scenario injector (.NET), Python FWA evaluator + scorecard CLI, Testcontainers Neo4j tests (both stacks)
- [ ] **S6** Investigator assistant (Python, Insights): catalog tool layer and guardrails, model router with cited answers, timeouts / retries / fallback / degraded answers / spend cap, OpenTelemetry tracing of model and tool calls, versioned question set with held-out split, no-model baseline, results table with cost and latency per question, replay evaluation in CI on every push and live runs on assistant changes, error analysis, MCP server over the same tools, container image built in CI with a documented deployment path
- [ ] **S5** PayerLens Insights (Python FastAPI): Databricks gold read-back with Mongo snapshot fallback incl. `/analytics/prior-auth/cms0057`, health checks, contract tests in both stacks, README diagrams + scorecard, coverage ≥ 80 % in both stacks, tag `v0.1.0`
- [ ] **S7** Policy-document retrieval (Python, Insights): public corpus with a recorded license basis, provenance per chunk, two chunking strategies, lexical / dense / hybrid search compared one factor at a time, retrieval evaluation with a held-out split, `search_policy` over HTTP and MCP, error analysis
- [ ] **S8** Multi-step agent and human approval (Python, Insights): plan-then-act loop with a step budget, evaluation against the single-step router, case proposals approved on the payload's hash, exactly-once execution with an outbox and replay, action safety evaluation
- [ ] **After the MVP** (only if time allows, in this order) · a second error-analysis round with a larger question set · a hosted Insights deployment · JWT bearer auth + persona role policies on the .NET API · cross-store care-gap outreach ranking ("why three stores?")

## 7. Evaluated and chose not to use

| Option | Why it was rejected (for this project) |
|---|---|
| **Azure Cosmos DB for MongoDB (vCore)** instead of Atlas | The goal is MongoDB itself; Atlas Free is a real MongoDB 8.0 replica set with the native aggregation engine, so skills transfer directly. Cosmos's MongoDB API diverges in index and aggregation behavior. |
| **EF Core MongoDB provider** (`MongoDB.EntityFrameworkCore`) | Hides the aggregation pipeline, index builders and BSON mapping this project sets out to exercise. Using the driver directly keeps them visible. |
| **Databricks MongoDB Spark Connector** (Mongo → Databricks direct) | Serverless compute does not support Maven coordinates or notebook JAR libraries, and Free Edition restricts outbound internet to trusted domains, so a live Atlas connection cannot be assumed. A file export to a Unity Catalog volume is deterministic, reproducible and cheaper. Kept as a documented alternative for a paid workspace. |
| **Lakeflow declarative pipeline (`@dp.expect`) for the MVP** | Allowed on Free Edition (one active pipeline per type), but a three-notebook Lakeflow Job is faster to build, easier to demo and shows the same medallion + data-quality pattern. The declarative version is a listed stretch goal. |
| **Neo4j GDS (Graph Data Science) algorithms** | Aura Graph Analytics sessions exist on the Free tier (one concurrent session, 4 h), but plain Cypher pattern matching already answers the SIU questions (rings, shared members). GDS would add setup time without a different story to tell — and it would need the same labeled scenarios to be evaluated, so the benchmark is the reusable part. |
| **Unlabeled anomaly scoring for FWA** | An outlier score with no ground truth cannot be given a precision or recall. Deterministic labeled scenarios (including benign look-alikes) make the detector falsifiable; the cost is that the labels are synthetic, which the scorecard states. |
| **LLM-generated Cypher (text-to-Cypher) for the investigator assistant** | Executing model-written queries against the graph is an injection and data-exfiltration surface. The assistant restricts the model to selecting an allow-listed, parameterized catalog query and validating its parameters with the same rules as the REST endpoints. |
| **An agent framework for the assistant** | The flow is one query selection, one read-only query and one answer. A framework would add a dependency and hide the steps that the evaluation and the traces need to see. |
| **A hosted evaluation or tracing product as the core** | Plain pytest graders and OpenTelemetry spans keep the results reproducible in CI and readable in any trace viewer. A viewer is optional. |
| **A reverse-proxy gateway as one front door** | Two base URLs with non-overlapping paths are documented; a gateway would add a third process without changing the design. |
| **A separate vector database for policy retrieval** | Atlas already holds the data and has both a lexical and a vector index type; a second store would add a writer and a service for a few thousand chunks. |
| **A hosted embedding API** | Per-call cost and a key in CI for a small corpus. Local embeddings keep CI reproducible; a hosted model can be added later as one more ablation row. |
| **Letting the model confirm its own actions** | Opening a case is a human decision. The model can only propose; an investigator approves the exact payload by its hash, on an authenticated route that no tool or MCP path can reach. |
| **Computing the CMS-0057-F metrics in MongoDB `$group`** | Works at this size, but the annual report is a full-history, auditable, re-runnable computation — the gold layer's job, with DQ gates and a run log. Mongo keeps the operational "what is about to breach" question. |
| **Claim nodes in the graph** | 1 claim = 1 node would be fine under the 200 k-node cap for 500 patients, but aggregated relationship properties (`REFERRED.count`, `TREATED_BY.paid`) answer the questions with ~95 % fewer nodes and faster traversals. Claim nodes are a stretch item for drill-down. |
| **Controllers / MVC** | Minimal APIs with typed results, endpoint filters and the .NET 10 built-in validation are smaller, faster to write and are what the OpenAPI generator targets first. |
| **Swashbuckle** | Replaced by the in-box `Microsoft.AspNetCore.OpenApi` generator (OpenAPI 3.1 in .NET 10) plus Scalar for the UI. |
| **Coverlet collector (`coverlet.collector` 10.1.0)** | Works with VSTest, but xunit.v3 4.x defaults to Microsoft Testing Platform v2 under the .NET 10 SDK; `Microsoft.Testing.Extensions.CodeCoverage` integrates with `dotnet test --coverage` without extra wiring. |
| **.NET Aspire** | Valuable for local orchestration, but both Mongo and Neo4j are cloud free tiers here and tests use Testcontainers, so Aspire would be a second orchestration layer. Not planned. |
| **Kafka / change streams for Mongo → Databricks sync** | Atlas Free supports change streams, but Free Edition Databricks cannot receive them (no inbound connectors, restricted egress). A nightly batch export is the honest fit for the free tiers. |
| **Django** for the Python service | Built for ORM- and admin-heavy applications. Insights is a thin read API over drivers with no relational database. |
| **Flask** for the Python service | No built-in request validation or OpenAPI generation; FastAPI + Pydantic v2 provide both. |
| **Rewriting the whole API in Python** | Loses the typed .NET domain records and the MongoDB C# / Neo4j .NET driver work. The split follows the consumer: lakehouse analytics and evaluation in Python, operations and the graph in .NET. |
| **Duplicating Cypher strings in both languages** | The two copies would drift. The catalog lives once in `contracts/cypher/`; .NET embeds the files and Python reads them. |
| **Polars / pandas for the pipeline** | Databricks runs Spark. Local tests use PySpark itself, so the code under test is the code that runs. |
| **Databricks Connect for unit tests** | Needs a live workspace and conflicts with `pyspark` in the same environment. A local SparkSession keeps the tests offline. |
| **Motor** (async MongoDB driver) | Deprecated since 2026-05-14; PyMongo's own async API (`AsyncMongoClient`) is GA and is its replacement. |
| **`databricks-sdk` statement execution** as the gold reader | A documented alternative (SQL Statement Execution REST API, named parameters, inline results; also synchronous, and needs a `warehouse_id`). The SQL connector was kept because it takes the warehouse HTTP path directly and returns rows through a standard DB-API cursor. |

## 8. Repository layout

```
payerlens/
├─ README.md
├─ LICENSE                       # MIT
├─ docs/                         # architecture, data model, API spec, test strategy, environment setup, evaluation
├─ pyproject.toml                # uv workspace root (members: databricks, insights); ruff + mypy config
├─ uv.lock
├─ .python-version               # 3.12 (matches Databricks serverless environment v5)
├─ contracts/                    # language-neutral, single source of truth for both stacks
│  ├─ cypher/*.cypher            # read-only catalog (embedded by CypherCatalog.cs, read by Python) + tool manifest for the assistant; write/ = Seeder-only statements
│  ├─ schemas/                   # envelope, problem, fwa_labels .schema.json (JSON Schema 2020-12)
│  └─ fixtures/                  # fwa_fixture_graph.cypher, pa_fixture_h9001_2024.json, cms0057_fixture_expected.json
├─ src/
│  ├─ PayerLens.Domain/          # records, value objects, no dependencies
│  ├─ PayerLens.Infrastructure/  # Mongo/, Graph/ adapters (CypherCatalog loads contracts/cypher as embedded resources)
│  ├─ PayerLens.Api/             # Minimal API host (operations + graph)
│  └─ PayerLens.Seeder/          # Synthea CSV → Mongo, Neo4j, JSONL export; PA generator; FWA scenario injector; --import-gold
├─ databricks/
│  ├─ pyproject.toml             # package payerlens_pipeline
│  ├─ src/payerlens_pipeline/    # schemas, bronze, silver, gold, cms0057, dq (pure functions)
│  ├─ notebooks/01_bronze_ingest.py
│  ├─ notebooks/02_silver_conform.py
│  ├─ notebooks/03_gold_marts.py  # thin wrappers (widgets + calls); gold incl. pa_cms0057_metrics_by_contract_year, pa_timeliness_breaches
│  ├─ tests/                     # pytest, local SparkSession fixture
│  ├─ databricks.yml             # bundle, only if the Free Edition spike passes [VERIFY]
│  └─ jobs/payerlens_nightly.json  # exported job definition (fallback path)
├─ insights/
│  ├─ pyproject.toml             # package payerlens_insights
│  ├─ src/payerlens_insights/    # main (FastAPI app + lifespan), settings, envelope, problems, routers/, readers/, mapping/, fwa/, assistant/ (tools, router, guardrails, reliability, tracing, mcp_server); after v0.1.0: retrieval/, actions/
│  ├─ evals/assistant/v1/        # question set (dev + held-out), recorded responses for replay
│  ├─ corpus/manifest.json       # policy documents: URL, version, effective date, sha256, license basis (text itself git-ignored; after v0.1.0)
│  ├─ search_indexes/            # Atlas Search and Vector Search index definitions (after v0.1.0)
│  ├─ Dockerfile                 # container image, built in CI
│  └─ tests/                     # unit/, integration/
├─ tests/
│  ├─ PayerLens.UnitTests/
│  └─ PayerLens.IntegrationTests/   # Testcontainers (Mongo + Neo4j), contract tests
├─ tools/synthea/                # git-ignored Synthea checkout + output
├─ .github/workflows/ci.yml      # jobs: dotnet, python (incl. assistant replay evaluation), insights-image; assistant-eval.yml = live evaluation on assistant changes
├─ global.json                   # SDK 10.0.4xx + MTP test runner
├─ Directory.Build.props         # Nullable, TreatWarningsAsErrors, LangVersion 14
├─ Directory.Packages.props      # central package management (pinned versions)
└─ PayerLens.slnx
```

## 9. How this was built

PayerLens is built with [Claude Code](https://claude.com/claude-code) as an AI pair programmer. Commits where Claude contributed carry a `Co-Authored-By: Claude` trailer, so the git history shows where it was used.

- **Method:** test-first (red, then green) for domain and pipeline logic; every change reviewed before it is committed; design decisions recorded as ADRs in the architecture doc.
- **Written by hand:** `[FILL as sessions complete]`
- **Where AI helped most:** `[FILL at v0.1.0]`
- **Where I overrode or corrected it:** `[FILL at v0.1.0]`

## 10. Sources (verified 2026-10-26)

- .NET 10 releases and 10.0.14 notes: https://github.com/dotnet/core/blob/main/release-notes/10.0/README.md · https://github.com/dotnet/core/blob/main/release-notes/10.0/10.0.14/10.0.14.md
- .NET support policy (LTS until Nov 2028): https://learn.microsoft.com/dotnet/core/releases-and-support
- C# 14: https://learn.microsoft.com/dotnet/csharp/whats-new/csharp-14
- ASP.NET Core 10 OpenAPI 3.1 / Minimal API validation: https://learn.microsoft.com/aspnet/core/fundamentals/openapi/aspnetcore-openapi?view=aspnetcore-10.0 · https://learn.microsoft.com/aspnet/core/fundamentals/validation?view=aspnetcore-10.0
- `dotnet test` with Microsoft Testing Platform (.NET 10 SDK): https://learn.microsoft.com/dotnet/core/testing/unit-testing-with-dotnet-test · coverage: https://learn.microsoft.com/dotnet/core/testing/microsoft-testing-platform-code-coverage
- xunit.v3 4.0.0 release notes: https://xunit.net/releases/v3/4.0.0 · NuGet xunit.v3 4.0.2: https://www.nuget.org/packages/xunit.v3
- MongoDB.Driver 3.13.0: https://www.nuget.org/packages/MongoDB.Driver · 3.0 upgrade guide: https://www.mongodb.com/docs/drivers/csharp/current/reference/upgrade/v3/
- Atlas Free cluster limits: https://www.mongodb.com/docs/atlas/reference/free-shared-limitations/ · Atlas getting started: https://www.mongodb.com/docs/atlas/getting-started/
- `mongoimport` (Database Tools 100.19.1): https://www.mongodb.com/docs/database-tools/mongoimport/
- Neo4j.Driver 6.4.0: https://www.nuget.org/packages/Neo4j.Driver · .NET driver manual: https://neo4j.com/docs/dotnet-manual/current/
- AuraDB Free quotas: https://neo4j.com/docs/aura/quotas-and-limits/ · instance actions (pause/delete): https://neo4j.com/docs/aura/preview/managing-instances/instance-actions/ · APOC on Aura: https://neo4j.com/docs/aura/platform/apoc/ · Cypher and Aura: https://neo4j.com/docs/cypher-manual/25/introduction/cypher-aura/
- Databricks Free Edition: https://docs.databricks.com/aws/en/getting-started/free-edition · limitations: https://docs.databricks.com/aws/en/getting-started/free-edition-limitations · serverless limitations: https://docs.databricks.com/aws/en/compute/serverless/limitations · serverless environment versions: https://docs.databricks.com/aws/en/release-notes/serverless/ (v5: https://docs.databricks.com/aws/en/release-notes/serverless/environment-version/five)
- Lakeflow Jobs: https://docs.databricks.com/aws/en/jobs/ · declarative pipelines Python ref: https://docs.databricks.com/aws/en/dlt/python-ref · expectations: https://docs.databricks.com/aws/en/ldp/expectations
- SQL Statement Execution API: https://docs.databricks.com/aws/en/dev-tools/sql-execution-tutorial · PAT: https://docs.databricks.com/aws/en/dev-tools/auth/pat · CLI `fs` commands: https://docs.databricks.com/aws/en/dev-tools/cli/fs-commands · volumes: https://learn.microsoft.com/azure/databricks/volumes/volume-files
- Synthea releases (v4.0.0, 2026-03-05): https://github.com/synthetichealth/synthea/releases · README: https://github.com/synthetichealth/synthea · CSV dictionary: https://github.com/synthetichealth/synthea/wiki/CSV-File-Data-Dictionary
- Testcontainers for .NET 4.16.0: https://www.nuget.org/packages/Testcontainers.MongoDb · https://www.nuget.org/packages/Testcontainers.Neo4j · xUnit v3 integration: https://dotnet.testcontainers.org/test_frameworks/xunit_net/
- Scalar.AspNetCore 2.18.3: https://www.nuget.org/packages/Scalar.AspNetCore · integration guide: https://scalar.com/scalar/scalar-api-references/integrations/net-aspnet-core
- GitHub Actions: https://github.com/actions/checkout/releases (v7.0.1) · https://github.com/actions/setup-dotnet/releases (v6.0.0)
- Visual Studio 2026 release notes (18.11.2, 2026-10-25): https://learn.microsoft.com/visualstudio/releases/2026/release-notes
- CMS-0057-F fact sheet (timeframes, 2026-01-01 and 2027-01-01 dates, annual public reporting, drug exclusion, impacted payers): https://www.cms.gov/newsroom/fact-sheets/cms-interoperability-and-prior-authorization-final-rule-cms-0057-f · 42 CFR 422.122(c) metric list, March 31 deadline, MA contract level, drug exclusion (eCFR; Cornell LII mirror used because the Federal Register/eCFR block automated fetches): https://www.ecfr.gov/current/title-42/section-422.122 · https://www.law.cornell.edu/cfr/text/42/422.122 · final rule 89 FR 8976 (2024-02-08): https://www.federalregister.gov/documents/2024/02/08/2024-00895/medicare-and-medicaid-programs-patient-protection-and-affordable-care-act-advancing-interoperability · CMS Prior Authorization API FAQ (CY2025 metrics due 2026-03-31; appeals aggregated across levels): https://www.cms.gov/priorities/burden-reduction/overview/interoperability/frequently-asked-questions/prior-authorization-api · decision timeframes codified at 42 CFR 422.568(b)(1) and 422.572(a)(1) `[VERIFY text; not fetched]`

Python service, pipeline package and shared contracts (verified 2026-12-02):

- FastAPI 0.165.0: https://pypi.org/project/fastapi/ · testing: https://fastapi.tiangolo.com/tutorial/testing/ · async tests: https://fastapi.tiangolo.com/advanced/async-tests/ · lifespan events: https://fastapi.tiangolo.com/advanced/events/ · testing lifespan: https://fastapi.tiangolo.com/advanced/testing-events/ · sync vs async routes: https://fastapi.tiangolo.com/async/
- Pydantic 2.14.4: https://pypi.org/project/pydantic/ · pydantic-settings 2.16.3: https://pypi.org/project/pydantic-settings/ · settings docs: https://github.com/pydantic/pydantic-settings/blob/main/docs/index.md
- uv 0.13.12: https://pypi.org/project/uv/ · https://github.com/astral-sh/uv/releases · ruff 0.17.6: https://pypi.org/project/ruff/ · mypy 2.4.1: https://pypi.org/project/mypy/ · pytest 9.2.0: https://pypi.org/project/pytest/ · pytest-cov 7.1.0: https://pypi.org/project/pytest-cov/ · httpx 0.29.0: https://pypi.org/project/httpx/ · asgi-lifespan 2.1.0: https://pypi.org/project/asgi-lifespan/
- GitHub Actions: https://github.com/astral-sh/setup-uv/releases (v10.4.1) · https://github.com/actions/setup-python/releases (v7.1.0)
- databricks-sql-connector 4.10.0: https://pypi.org/project/databricks-sql-connector/ · README: https://github.com/databricks/databricks-sql-python · native parameters: https://github.com/databricks/databricks-sql-python/blob/main/docs/parameters.md · docs: https://docs.databricks.com/dev-tools/python-sql-connector · databricks-sdk 0.171.0 (statement execution alternative): https://pypi.org/project/databricks-sdk/ · https://github.com/databricks/databricks-sdk-py/blob/main/docs/workspace/sql/statement_execution.rst
- Neo4j Python driver 6.4.1: https://pypi.org/project/neo4j/ · async API: https://github.com/neo4j/neo4j-python-driver/blob/6.x/docs/source/async_api.rst
- PyMongo 4.20.2: https://pypi.org/project/pymongo/ · async API GA (4.13) and Motor migration: https://www.mongodb.com/docs/languages/python/pymongo-driver/current/reference/release-notes/ · https://www.mongodb.com/docs/languages/python/pymongo-driver/current/reference/migration/ · Motor deprecation: https://pypi.org/project/motor/
- testcontainers-python 4.15.0: https://pypi.org/project/testcontainers/ · Neo4j module: https://testcontainers-python.readthedocs.io/en/latest/modules/neo4j/README.html · container lifecycle: https://github.com/testcontainers/testcontainers-python/blob/main/docs/features/creating_container.md
- PySpark 4.1.x: https://pypi.org/project/pyspark/#history · Spark 4.1.0 docs (Java 17/21): https://spark.apache.org/docs/4.1.0/index.html · `assertDataFrameEqual`: https://spark.apache.org/docs/4.1.0/api/python/reference/api/pyspark.testing.assertDataFrameEqual.html · Hadoop on Windows (`winutils`): https://cwiki.apache.org/confluence/display/HADOOP2/WindowsProblems
- Databricks Connect version compatibility (serverless environment v5 = Databricks Connect 18): https://docs.databricks.com/aws/en/dev-tools/databricks-connect/requirements · install (conflicts with pyspark): https://docs.databricks.com/aws/en/dev-tools/databricks-connect/python/install · Databricks Runtime release notes: https://docs.databricks.com/aws/en/release-notes/runtime/
- Declarative Automation Bundles: https://docs.databricks.com/aws/en/dev-tools/bundles/ · examples: https://docs.databricks.com/aws/en/dev-tools/bundles/examples · `default_python` template: https://github.com/databricks/bundle-examples/blob/main/default_python/databricks.yml · serverless dependencies: https://docs.databricks.com/aws/en/compute/serverless/dependencies · Databricks CLI v1.29.0: https://github.com/databricks/cli/releases · Free Edition bundles community thread (unofficial): https://community.databricks.com/t5/get-started-discussions/free-edition-and-databricks-asset-bundles/m-p/122137
- JSON Schema validators: `jsonschema` 4.26.0: https://pypi.org/project/jsonschema/ · `JsonSchema.Net` 9.7.1: https://www.nuget.org/packages/JsonSchema.Net · https://docs.json-everything.net/schema/basics/

Investigator assistant (checked 2026-12-09):

- MCP Python SDK (v2 stable line, `MCPServer`, transports, in-memory client tests): https://github.com/modelcontextprotocol/python-sdk · https://py.sdk.modelcontextprotocol.io/
- OpenTelemetry GenAI semantic conventions (Development stability; moved to their own repository): https://github.com/open-telemetry/semantic-conventions-genai · attribute registry: https://github.com/open-telemetry/semantic-conventions/blob/main/docs/registry/attributes/gen-ai.md
- Atlas search index limit on Free clusters (3): https://www.mongodb.com/docs/atlas/operator/current/ak8so-create-atlas-search-index/ · `$rankFusion` (MongoDB 8.0+): https://www.mongodb.com/docs/manual/reference/operator/aggregation/rankfusion/ · hybrid search: https://www.mongodb.com/docs/vector-search/hybrid-search/vector-search-with-full-text-search/ · local Atlas with Docker: https://www.mongodb.com/docs/atlas/cli/current/atlas-cli-deploy-docker/
- FastEmbed (default `BAAI/bge-small-en-v1.5`, 384 dimensions): https://github.com/qdrant/fastembed
- MCP Python SDK elicitation (protocol-version limit of `ctx.elicit()`): https://github.com/modelcontextprotocol/python-sdk/blob/main/docs/handlers/elicitation.md
- Medicare Coverage Database download licenses (ADA, AMA, NUBC; why coverage policies are excluded): https://www.cms.gov/medicare-coverage-database/help/all-page-help-text.aspx · CMS.gov as a public domain site: https://www.cms.gov/about-cms/web-policies-important-links/about-website/link-to-us
