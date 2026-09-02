<div align="center">

**🌐 Choose Language / Selecione o Idioma / Elija el Idioma**

[![🇺🇸 English](https://img.shields.io/badge/🇺🇸%20English-Current-005CA5?style=for-the-badge)](README.md)&nbsp;&nbsp;&nbsp;[![🇧🇷 Português](https://img.shields.io/badge/🇧🇷%20Português-README__PT.md-009C3B?style=for-the-badge)](README_PT.md)&nbsp;&nbsp;&nbsp;[![🇪🇸 Español](https://img.shields.io/badge/🇪🇸%20Español-README__ES.md-C60B1E?style=for-the-badge)](README_ES.md)

</div>

---

<div align="center">

```
 ██████╗███████╗██████╗ ███████╗███╗   ██╗████████╗
██╔════╝██╔════╝██╔══██╗██╔════╝████╗  ██║╚══██╔══╝
██║     █████╗  ██║  ██║█████╗  ██╔██╗ ██║   ██║
██║     ██╔══╝  ██║  ██║██╔══╝  ██║╚██╗██║   ██║
╚██████╗███████╗██████╔╝███████╗██║ ╚████║   ██║
 ╚═════╝╚══════╝╚═════╝ ╚══════╝╚═╝  ╚═══╝   ╚═╝
   Actuarial engine for general insurance — built from the distributions up
```

---

[![C#](https://img.shields.io/badge/C%23-13-68217A?style=for-the-badge&logo=csharp&logoColor=white)](https://dotnet.microsoft.com/)
[![.NET](https://img.shields.io/badge/.NET-10-512BD4?style=for-the-badge&logo=dotnet&logoColor=white)](https://dotnet.microsoft.com/)
[![xUnit](https://img.shields.io/badge/xUnit-2.9.3-C64322?style=for-the-badge&logo=xunit&logoColor=white)]()
[![Dependencies](https://img.shields.io/badge/Runtime%20Dependencies-0-10B981?style=for-the-badge&logo=clean-translate&logoColor=white)]()
[![Domain](https://img.shields.io/badge/Domain-General%20Insurance-FF6B35?style=for-the-badge&logo=pricetag&logoColor=white)]()
[![Status](https://img.shields.io/badge/Status-Solid-10B981?style=for-the-badge&logo=checkmarx&logoColor=white)]()

<br/>

> **Every special function, every RNG, every severity and frequency law, and the closed forms
> that carry them — all in this repository, because they are the thing being built.**
> No dependencies outside the test framework. Every number is checked against something that is
> not itself: the simulation against Panjer's recursion, each limited expected value against a
> numerical integration of its own survival function.

<br/>

![Files](https://img.shields.io/badge/Source%20Files-28-512BD4?style=flat-square)
![Lines](https://img.shields.io/badge/Lines%20incl.%20tests-~7%2C950-10B981?style=flat-square)
![Tests](https://img.shields.io/badge/Tests-127-8B5CF6?style=flat-square)
![Severity Laws](https://img.shields.io/badge/Severity%20Laws-6-FCC624?style=flat-square)
![Frequency Laws](https://img.shields.io/badge/Frequency%20Laws-3-3DDC84?style=flat-square)
![RNG](https://img.shields.io/badge/RNG-xoshiro256**-FF6B35?style=flat-square)

</div>

---

## 📑 Table of Contents

<details>
<summary>▶️ <strong>Click to expand / collapse this section</strong></summary>

<table>
<tr>
<td valign="top" width="50%">

**🏗️ System**
- [Overview](#-overview)
- [System Architecture](#-system-architecture)
- [Technology Stack](#-technology-stack)
- [Design Patterns](#-design-patterns-applied)
- [Project Structure](#-project-structure)

**📦 Modules**
- [Numerics — Special Functions](#-numerics--special-functions)
- [Distributions — Risk Models](#-distributions--risk-models)
- [Risk — Collective Model](#-risk--collective-model)
- [Simulation — Monte Carlo](#-simulation--monte-carlo)
- [Rating — Premiums & Credibility](#-rating--premiums--credibility)
- [Underwriting — Decisions](#-underwriting--decisions)
- [Reinsurance — Treaties](#-reinsurance--treaties)
- [Reserving — IBNR](#-reserving--ibnr)

</td>
<td valign="top" width="50%">

**💼 Business**
- [Business Rules](#-business-rules)
- [Functional Requirements](#-functional-requirements)
- [Non-Functional Requirements](#-non-functional-requirements)

**📐 Design**
- [Data Model](#-data-model)
- [System Flows](#-system-flows)

**🔐 Security & Ops**
- [Security](#-security)
- [Installation & Execution](#-installation--execution)
- [Automated Tests](#-automated-tests)
- [Metrics & Monitoring](#-metrics--monitoring)
- [Known Limitations](#-known-limitations)

</td>
</tr>
</table>

---

</details>

## 🌟 Overview

<details>
<summary>▶️ <strong>Click to expand / collapse this section</strong></summary>

**Cedent** is an actuarial engine for **general insurance**: risk models, Monte Carlo simulation of claims, a policy rating engine, an underwriting rule engine, reinsurance treaty calculation, and IBNR reserving — written from the distributions up.

Because the special functions, the random number generator, every severity and frequency law, and every closed form they carry *are* the thing being built, they all live in this repository explicitly. There are no dependencies outside the test framework.

```
$ cedent simulate

commercial property, 45 claims a year
  frequency        NegativeBinomial(r=75, beta=0.6), mean 45.00, dispersion 1.60
  severity         Lognormal(mu=9.8508, sigma=1.5174), mean 60,000, cv 3.00
  expected loss    2,700,000
  standard dev.    1,310,420  (cv 0.485)
  variance from    15.1 % frequency, 84.9 % severity

                         simulated           exact    difference
mean                     2,703,477       2,699,981        0.13 %
standard dev.            1,326,343       1,310,747        1.19 %
median                   2,454,165       2,450,000        0.17 %
99th percentile          7,099,688       7,075,000        0.35 %
99.5th (VaR)             8,285,262       8,325,000       -0.48 %
99.5th (TVaR)           11,120,015      11,113,632        0.06 %
```

Two columns, two entirely different algorithms: the left is half a million simulated years; the right is **Panjer's recursion**, which computes the aggregate loss distribution exactly and draws no random numbers at all.

### 🎯 System Objectives

| Objective | Description |
|-----------|-------------|
| 🧮 **Survives an auditor** | Every number is checked against something that is not itself |
| 🔬 **Built from the distributions up** | Special functions, RNG and laws are first-class, not plumbing |
| ⚖️ **Exact where it can be** | Closed forms and Panjer's recursion instead of simulation alone |
| 🚫 **Zero runtime dependencies** | The engine, the laws and the closed forms are the product |
| 🔁 **Regulatory reproducibility** | Parallel and serial runs agree to the last digit |

---

</details>

## 🏗️ System Architecture

<details>
<summary>▶️ <strong>Click to expand / collapse this section</strong></summary>

### Module Map

```mermaid
flowchart TD
    SUBGRAPH[Numerics<br/>special functions · xoshiro256**]
    DIST[Distributions<br/>severity · frequency · closed forms]
    RISK[Risk<br/>collective model · layered severity · Panjer]
    SIM[Simulation<br/>Monte Carlo · loss distributions · risk measures]
    RATE[Rating<br/>plans · factors · credibility]
    UND[Underwriting<br/>declarative rules · decisions]
    REIN[Reinsurance<br/>treaties · programmes]
    RES[Reserving<br/>chain ladder · Mack · BF · Cape Cod]

    SUBGRAPH --> DIST
    DIST --> RISK
    RISK --> SIM
    DIST --> RATE
    DIST --> REIN
    RES --> REIN

    style SUBGRAPH fill:#1a3a1a,color:#fff
    style DIST fill:#1e3a5f,color:#fff
    style RISK fill:#3a1a1a,color:#fff
    style SIM fill:#2a1a3a,color:#fff
    style RATE fill:#3a2a1a,color:#fff
    style UND fill:#1a2a3a,color:#fff
    style REIN fill:#2a3a1a,color:#fff
    style RES fill:#3a1a2a,color:#fff
```

> [!NOTE]
> `Undertaking` depends on nothing but the distributions: rating and credibility live on top of the same risk models. Every module is a C# namespace plus its tests.

### Layered Severity — a Decorator

```mermaid
flowchart LR
    RAW["Pareto severity"] -->|"deductible d"| LOW["LayeredSeverity"]
    LOW -->|"limit u"| LAY["excess E[min(X,u)] - E[min(X,d)]"]
    LAY --> P["Panjer recursion"]
    LAY --> S["simulation"]
    LAY --> R["rating engine"]
```

The Panjer recursion, the simulation and the rating engine all work on a layered risk without knowing it is one.

---

</details>

## 🛠️ Technology Stack

<details>
<summary>▶️ <strong>Click to expand / collapse this section</strong></summary>

| Layer | Technology | Purpose |
|-------|-----------|---------|
| 🧠 **Language** | C# 13 / .NET 10 | The whole engine |
| 🧪 **Tests** | xUnit 2.9.3 + Microsoft.NET.Test.Sdk 17.14.1 | The only external dependency |
| 🎲 **RNG** | xoshiro256** seeded via SplitMix64 | Reproducible streams per trial |
| 📚 **Numerics** | Own implementation | `erf`, `Φ`, `Φ⁻¹`, `Γ`, incomplete beta — no external math library |
| 🖥️ **CLI** | C# `src/Cedent.Cli` | `rate`, `underwrite`, `simulate`, `reinsure`, `reserve`, `demo` |
| 🗄️ **Persistence** | In-memory model only | No database, no external I/O |

---

</details>

## 📐 Design Patterns Applied

<details>
<summary>▶️ <strong>Click to expand / collapse this section</strong></summary>

| Pattern | Where | Rationale |
|---------|-------|-----------|
| 🧱 **Decorator** | `LayeredSeverity` wraps a severity with deductible + limit | The recursion, simulation and rating do not know they price an excess |
| 🔁 **Strategy in extension methods** | `LayerExpectedValue` and friends | Default interface members forced callers to cast a `Pareto` to ask for a layer cost |
| 🧮 **Exact reference (Panjer)** | Aggregate loss distribution | Validates the simulation against an algorithm that draws no random numbers |
| 🎲 **Seeded per-trial streams** | Simulation | Answer never depends on thread count or schedule |
| 📜 **Declarative rules** | Underwriting | Rules as data, arbitrated by severity, every rule always runs |
| 🧩 **Stacked treaties** | Reinsurance | Each treaty sees what the one before it left — order is part of the contract |

---

</details>

## 📁 Project Structure

<details>
<summary>▶️ <strong>Click to expand / collapse this section</strong></summary>

```
cedent/
│
├── 📂 src/
│   ├── 📂 Cedent/                   # the engine (28 files, ~7,950 lines incl. tests)
│   │   ├── 📂 Numerics/             # special functions, xoshiro256** reproducible streams
│   │   ├── 📂 Distributions/        # severity & frequency laws, closed forms
│   │   ├── 📂 Risk/                 # collective risk model, layered severity, Panjer
│   │   ├── 📂 Simulation/           # Monte Carlo, loss distributions, risk measures
│   │   ├── 📂 Rating/               # rating plans, factors, premium build-up, credibility
│   │   ├── 📂 Underwriting/         # declarative rules, decisions, portfolio reports
│   │   ├── 📂 Reinsurance/          # treaties and programmes
│   │   └── 📂 Reserving/            # triangles, chain ladder, Mack, BF, Cape Cod
│   └── 📂 Cedent.Cli/               # worked example of all of it on one book
│
├── 📂 tests/Cedent.Tests/           # 127 xUnit tests
│
├── 📄 README.md                     # 🇺🇸 English (primary)
├── 📄 README_PT.md                  # 🇧🇷 Português
└── 📄 README_ES.md                  # 🇪🇸 Español
```

---

</details>

## 📦 System Modules

<details>
<summary>▶️ <strong>Click to expand / collapse this section</strong></summary>

### 📚 Numerics — Special Functions

`erf`, the normal CDF `Φ` and its inverse, the gamma function, the incomplete beta — implemented here, each checked against published values. The RNG is xoshiro256** seeded through SplitMix64, arranged so that **the answer does not depend on the number of threads**.

### 📊 Distributions — Risk Models

Severity: exponential, lognormal, Pareto, gamma, Weibull, empirical. Frequency: Poisson, negative binomial, binomial. Each carries its moments, CDF, quantile, sampler and **limited expected value** — `E[min(X, d)]`, the quantity almost everything here is built from, in closed form for all six severity laws. A deductible, a policy limit, a reinsurance layer and a franchise are all differences of two LEVs.

The Pareto returns an *infinite* mean when `α ≤ 1` rather than throwing — that is the truth about liability and catastrophe layers, and a layer on such a risk still has a perfectly finite cost, which is the entire reason reinsurance can be written on it.

### 🎱 Risk — Collective Model

Aggregate loss of `S = X₁ + … + X_N`, `LayeredSeverity` as a decorator, and **Panjer's recursion**, which produces the exact aggregate loss distribution with no random numbers.

### 🎲 Simulation — Monte Carlo

xoshiro256** streams per trial — each trial draws from its own generator derived from the run's seed and the trial's index and nothing else, so trial 4,271 draws the same numbers whether it ran first, last, or on another machine. Value at risk, tail value at risk, return periods and a standard error on every one of them.

### 💰 Rating — Premiums & Credibility

A multiplicative plan of the kind a Poisson or gamma GLM with a log link produces, with a quote that explains itself step by step. The loading is a **division**: `office = (risk premium + fixed expense) / (1 − commission − expense − profit)`. Also Bühlmann–Straub and limited-fluctuation credibility — the negative between-risk variance is reported, not clamped: it means the observed differences are no larger than luck, and the honest answer is a credibility of zero.

### 📋 Underwriting — Decisions

Declarative rules producing accept, load, refer or decline, arbitrated by severity. **Every rule runs, always** — stopping at the first decline hides the other reasons. A rule that cannot see the data it needs returns a *referral*, not an acceptance.

### 🔁 Reinsurance — Treaties

Quota share, surplus share, per-risk and per-occurrence excess of loss with reinstatements, and aggregate stop loss — stacked into a programme and applied in order, each treaty seeing what the one before it left. Reinstatements are pro rata to amount, capping the annual recovery at `(n+1)` limits.

### 🗂️ Reserving — IBNR

Chain ladder, **Mack's standard error** (not the square root of the sum of the squares — the years share their estimated development factors, and the cross terms add about fifteen per cent on the standard triangle), Bornhuetter–Ferguson, Cape Cod and tail factors.

---

</details>

## 📋 Business Rules

<details>
<summary>▶️ <strong>Click to expand / collapse this section</strong></summary>

| # | Rule | Detail |
|---|------|--------|
| **BR-01** | The loading is a division | `(risk premium + fixed expense) / (1 − commission − expense − profit)`. Multiplying by `1 + 0.32` instead of dividing by `1 − 0.32` undercharges ~11% of the office premium |
| **BR-02** | Infinite mean is reported, not thrown | Pareto with `α ≤ 1` has no finite mean — but a layer on it is still priced in closed form |
| **BR-03** | Treaty order is part of the contract | Quota share first, then layers on the retention; reversing them produces recoveries wrong in both treaties and a total that still looks plausible |
| **BR-04** | Reinstatements are modelled properly | Pro rata to amount, annual recovery capped at `(n+1)` limits — a layer without them overstates protection in exactly the years it was bought for |
| **BR-05** | Every underwriting rule runs, always | Collecting every finding is the difference between a rule engine and a chain of `if` statements |
| **BR-06** | Missing data ⇒ referral, not acceptance | A rule that cannot see its data has not approved the risk — it has failed to consider it |
| **BR-07** | Negative credibility is reported, not clamped | It means the observed differences are no larger than luck; the honest credibility is zero |
| **BR-08** | Mack's total is not quadrature | Accident years share development factors; adding them in quadrature understates the total uncertainty |
| **BR-09** | The lattice refuses when it cannot be honest | If the severity's quantile can't size the lattice, it says what to do instead of returning a wrong tail |

---

</details>

## ✨ Functional Requirements

<details>
<summary>▶️ <strong>Click to expand / collapse this section</strong></summary>

| ID | Requirement | Priority | Status |
|----|-------------|----------|--------|
| **RF-01** | Six severity laws & three frequency laws with moments, CDF, quantile, sampler and closed-form LEV | 🔴 High | ✅ Implemented |
| **RF-02** | Panjer's recursion for the exact aggregate loss distribution | 🔴 High | ✅ Implemented |
| **RF-03** | Monte Carlo engine with reproducible per-trial streams | 🔴 High | ✅ Implemented |
| **RF-04** | VaR, TVaR, return periods with standard errors | 🔴 High | ✅ Implemented |
| **RF-05** | Self-explaining multiplicative rating plan | 🔴 High | ✅ Implemented |
| **RF-06** | Division loading and two credibility methods | 🔴 High | ✅ Implemented |
| **RF-07** | Declarative underwriting: accept / load / refer / decline | 🔴 High | ✅ Implemented |
| **RF-08** | Five treaty types stacked in order, with reinstatements | 🟡 Medium | ✅ Implemented |
| **RF-09** | Chain ladder, Mack, Bornhuetter–Ferguson, Cape Cod, tail factors | 🟡 Medium | ✅ Implemented |
| **RF-10** | CLI commands: `rate`, `underwrite`, `simulate`, `reinsure`, `reserve`, `demo` | 🟡 Medium | ✅ Implemented |
| **RF-11** | Every quantity cross-checked against an independent method | 🔴 High | ✅ Implemented |

---

</details>

## ⚙️ Non-Functional Requirements

<details>
<summary>▶️ <strong>Click to expand / collapse this section</strong></summary>

| ID | Category | Requirement | Target |
|----|----------|-------------|--------|
| **RNF-01** | 🔁 Determinism | Parallel and serial runs agree | To the last digit (asserted by test) |
| **RNF-02** | 🔍 Auditability | Every premium derivable step by step | Regulator- and broker-ready quote |
| **RNF-03** | 🚫 Dependencies | Runtime dependencies outside the engine | Zero |
| **RNF-04** | ⚖️ Correctness | Everything checked against an independent method | Panjer, numerical integration, published values |
| **RNF-05** | ⚡ Performance | Panjer recursion stays feasible | Lattice sized from the severity's own quantile function |
| **RNF-06** | 🧱 Honesty under failure | Refuse with instructions, never fake a number | Lattice, referral decisions, negative credibility |

---

</details>

## 🗄️ Data Model

<details>
<summary>▶️ <strong>Click to expand / collapse this section</strong></summary>

> [!NOTE]
> Cedent is an in-memory computing engine: no persistence layer. Its "data model" is the family of mathematical and portfolio types.

### Core Types

```mermaid
erDiagram
    DISTRIBUTION ||--o{ SEVERITY : "six laws"
    DISTRIBUTION ||--o{ FREQUENCY : "three laws"
    SEVERITY }o--o{ LEV : "closed form E[min(X,d)]"
    LEV }o--o{ LAYER : "deductible / limit / franchise"
    FREQUENCY ||--o{ COLLECTIVE : "aggregate S = X1+...+XN"
    SEVERITY ||--o{ COLLECTIVE : ""
    COLLECTIVE ||--o{ PANJER : "exact distribution"
    COLLECTIVE ||--o{ SIMULATION : "per-trial streams"
    TREATY }o--o{ PROGRAMME : "stacked in order"
    RESERVING ||--o{ TRIANGLE : "chain ladder / Mack / BF / Cape Cod"
```

| Type | Role |
|------|------|
| `ISeverityDistribution` is not the pattern | `LayerExpectedValue` etc. are extension methods |
| `LayeredSeverity` | Deductible-and-limit transform as a decorator |
| `CollectiveRiskModel` | Frequency + severity → aggregate loss distribution |
| `RatingPlan` | Multiplicative factors, quote derivation |
| `UnderwritingRule` | Declarative decision, arbitrated by severity |
| `Treaty` / `Programme` | Stacked reinsurance contracts, applied in order |
| `Triangle` | Paid/incurred development data for reserving |

---

</details>

## 🔄 System Flows

<details>
<summary>▶️ <strong>Click to expand / collapse this section</strong></summary>

### Simulation Flow

```mermaid
flowchart TD
    A([seed + trial index]) --> B[xoshiro256** per-trial stream]
    B --> C[draw claim count N]
    C --> D[draw severities X1..Xn]
    D --> E[sum into aggregate year S]
    E --> F{all half-million trials?}
    F -->|no| B
    F -->|yes| G[empirical loss distribution]
    G --> H[VaR / TVaR / return periods / standard errors]
    H --> I[compare against Panjer exact]
```

### Reinsurance Programme Flow

```mermaid
flowchart TD
    A([original loss]) --> B[quota share cedes its share]
    B --> C[XoL layers attach to the retention]
    C --> D[aggregate stop loss on the remainder]
    D --> E[net retained loss]
    E --> F{second stacking order}
    F -->|same loss| G[recoveries differ — order is contractual]
```

### Underwriting Decision Flow

```mermaid
flowchart TD
    A([risk submission]) --> B[run EVERY rule]
    B --> C{missing data?}
    C -->|yes| D[REFER — not approved]
    C -->|no| E[collect all findings]
    E --> F[arbitrate by severity: accept / load / refer / decline]
```

---

</details>

## 🔐 Security

<details>
<summary>▶️ <strong>Click to expand / collapse this section</strong></summary>

### Implemented Controls

| Control | Implementation | Effect |
|---------|---------------|--------|
| 🧮 **Numerical integrity** | Every output cross-checked against an independent method | A wrong but plausible number is caught, not shipped |
| 🔢 **Provenance of randomness** | Seed + trial index → deterministic stream | Results reproducible across machines and thread counts |
| 📉 **Honest failures** | Lattice refusal, negative credibility, referrals | No invented precision in tails or decisions |
| 🚫 **Zero attack surface** | No network I/O, no database, no external calls | Nothing to attack beyond a CLI over stdin/stdout |

### Known Security Limitations

| Limitation | Risk | Mitigation path |
|------------|------|-----------------|
| 🖥️ **Console CLI only** | Results are computed locally by whoever runs it | Package as a service/reporting layer for shared workloads |
| 📄 **No data validation layer** | Malformed triangle inputs could produce misleading reserving output | Add schema validation on portfolio/triangle inputs |

---

</details>

## 🚀 Installation & Execution

<details>
<summary>▶️ <strong>Click to expand / collapse this section</strong></summary>

### Prerequisites

```bash
dotnet --version    # SDK .NET 10
```

### Run the tests

```bash
dotnet test                                   # 127 tests
```

### Run the demo

```bash
dotnet run --project src/Cedent.Cli -c Release -- demo
```

### CLI Commands

| Command | Does |
|---------|------|
| `rate` | Premium build-up on a book |
| `underwrite` | Decision on a submission |
| `simulate` | Monte Carlo loss distribution vs Panjer exact |
| `reinsure` | Programme recoveries and net positions |
| `reserve` | Chain ladder / Mack / BF / Cape Cod on a triangle |
| `demo` | A worked example of all of it on one book |

---

</details>

## 🧪 Automated Tests

<details>
<summary>▶️ <strong>Click to expand / collapse this section</strong></summary>

> [!IMPORTANT]
> Everything is checked against something that is not itself. A Monte Carlo loss engine is very easy to write in a way that is subtly wrong — so most of the work here went into arranging that there is always an independent referee.

| What | Checked Against |
| --- | --- |
| The simulation | Panjer's recursion — exact, deterministic, no random numbers |
| Every limited expected value | Numerical integration of that distribution's own survival function |
| Compound moments | `Var[S] = E[N]Var[X] + Var[N]E[X]²`; for compound Poisson, `λE[X²]` |
| Mack's standard error | The published 2,447,095 for the Taylor–Ashe triangle |
| The chain ladder | The published 18,680,856 for the same |
| Per-risk excess of loss | `E[N] × E[layer]`, both in closed form |
| The special functions | Published values for `erf`, `Φ`, `Φ⁻¹`, `Γ`, the incomplete beta |

### Three Bugs Worth Writing Down

| # | What went wrong | The fix |
|---|-----------------|---------|
| 🐛 1 | Panjer's l lattice heuristic understated heavy-tailed reach; the "grow until captured" fix was quadratic and never finished | Size the lattice once from the severity's own quantile function; refuse immediately when not computable, saying what to do instead |
| 🐛 2 | The reported SE on the 99.5th percentile was larger than the percentile — a fixed half-per-cent window reached past the last observation | Use a proper density estimate in the finite difference |
| 🐛 3 | Default interface members forced casting a `Pareto` to ask for a layer cost | `LayerExpectedValue` & friends are extension methods now |

`dotnet test` takes **127 tests**; several failures during the build were wrong premises in the author's own tests, not the code.

---

</details>

## 📊 Metrics & Monitoring

<details>
<summary>▶️ <strong>Click to expand / collapse this section</strong></summary>

| Metric | Value |
|--------|-------|
| Source files (engine opposite) | 28 |
| Lines including tests | ~7,950 |
| Tests | 127 |
| Severity laws (closed-form LEV) | 6 |
| Frequency laws | 3 |
| Treaty types | 5 + aggregate stop loss |
| Runtime dependencies | 0 |
| Target framework | .NET 10 |
| RNG | xoshiro256** → SplitMix64 |
| Simulation scale | 500,000 simulated years |

### Diagnostic Commands

```bash
dotnet test
dotnet run --project src/Cedent.Cli -c Release -- demo
```

---

</details>

## ⚠️ Known Limitations

<details>
<summary>▶️ <strong>Click to expand / collapse this section</strong></summary>

| Category | Issue | Status |
|----------|-------|--------|
| 🖥️ **Console-only** | No HTTP API, service layer or reporting front-end | ⚠️ Out of scope — a computing engine |
| 🗄️ **In-memory model** | Portfolios and triangles are built in code, not loaded from files | ⚠️ Future work — importers/exporters |
| 🌀 **Heavy-tail lattice** | Panjer on extreme Pareto tails can still exceed feasible lattice sizes | ⚠️ Refuses honestly with instructions |
| 📊 **Single-machine scaling** | The half-million-trial simulation runs on one process | ⚠️ Future work — distributed trials (streams are already per-trial reproducible) |

</details>

---

<div align="center">

---

### 📊 Cedent

*An actuarial engine, built from the distributions up.*

[![C#](https://img.shields.io/badge/Powered%20by-C%23%20%2F%20.NET%2010-68217A?style=flat-square&logo=csharp&logoColor=white)]()
[![xUnit](https://img.shields.io/badge/Tested%20with-xUnit%20127%20tests-C64322?style=flat-square&logo=xunit&logoColor=white)]()
[![Zero Deps](https://img.shields.io/badge/Zero%20Runtime%20Dependencies-10B981?style=flat-square)]()

<br/>

```
"Every number is checked against something that is not itself."
```

</div>