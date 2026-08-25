# cedent

An actuarial engine for general insurance: risk models, Monte Carlo simulation of claims, a
policy rating engine, an underwriting rule engine, reinsurance treaty calculation, and IBNR
reserving.

Written from the distributions up — the special functions, the random number generator, every
severity and frequency law and every closed form they carry are in this repository, because
they are the thing being built. No dependencies outside the test framework.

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

Two columns, two entirely different algorithms. The left is half a million simulated years; the
right is Panjer's recursion, which computes the aggregate loss distribution exactly and draws no
random numbers at all.

## Everything is checked against something that is not itself

A Monte Carlo loss engine is very easy to write in a way that is subtly wrong. A claim count
drawn once too often, a layer applied to the wrong quantity, a variance that comes out plausible
and is not the right one — none of it shows, because the output is random and there is nothing
to compare it against. So most of the work here went into arranging that there always is:

| what | checked against |
| --- | --- |
| the simulation | Panjer's recursion — exact, deterministic, no random numbers |
| every limited expected value | numerical integration of that distribution's own survival function |
| compound moments | `Var[S] = E[N]Var[X] + Var[N]E[X]²`, and for a compound Poisson, `λE[X²]` |
| Mack's standard error | the published 2,447,095 for the Taylor–Ashe triangle |
| the chain ladder | the published 18,680,856 for the same |
| per-risk excess of loss | `E[N] × E[layer]`, both in closed form |
| the special functions | published values for `erf`, `Φ`, `Φ⁻¹`, `Γ`, the incomplete beta |

`E[min(X, d)]` — the limited expected value — is the quantity almost everything here is built
from. A deductible, a policy limit, a reinsurance layer and a franchise are all differences of
two of them. It is in closed form for all six severity distributions, which is what lets a
reinsurance layer be priced exactly rather than simulated. Each of those six formulas has its
own incomplete gamma or normal CDF and its own opportunity for a transcription error, and every
one of them is checked by integrating the survival function of the distribution it came from.

## What is here

### Risk models — `Distributions/`, `Risk/`

Severity: exponential, lognormal, Pareto, gamma, Weibull, and empirical. Frequency: Poisson,
negative binomial, binomial. Each carries its moments, CDF, quantile, sampler and limited
expected value.

The Pareto returns an *infinite* mean when α ≤ 1 rather than throwing, because that is the
truth about liability and catastrophe layers, and a layer on such a risk still has a perfectly
finite cost — which is the entire reason reinsurance can be written on it.

`LayeredSeverity` is the deductible-and-limit transformation as a decorator, so the Panjer
recursion, the simulation and the rating engine all work on a layered risk without knowing it
is one.

### Simulation — `Simulation/`

xoshiro256\*\* seeded through SplitMix64, and **the answer does not depend on the number of
threads**. Each trial gets its own generator, derived from the run's seed and the trial's index
and nothing else, so trial 4,271 draws the same numbers whether it ran first, last, or on
another machine. A shared generator behind a lock is reproducible only for a fixed thread count
on a fixed schedule, which is not reproducible — and reproducibility here is a regulatory
expectation, not a convenience. There is a test asserting that parallel and serial runs agree
to the last digit.

Value at risk, tail value at risk, return periods, and a standard error on every one of them.

### Rating — `Rating/`

A multiplicative plan of the kind a Poisson or gamma GLM with a log link produces, with a
quote that explains itself step by step — a regulator can ask for the derivation of any premium
charged, and a broker certainly will.

The loading is a **division**:

```
office = (risk premium + fixed expense) / (1 - commission - expense - profit)
```

Commission is a proportion of what the customer pays, not of the expected claims. Multiplying
by `1 + 0.32` instead of dividing by `1 - 0.32` undercharges by about eleven per cent of the
office premium, comfortably more than the profit margin it was meant to contain.

Also Bühlmann-Straub and limited-fluctuation credibility. The Bühlmann estimator can return a
*negative* between-risk variance, and it is reported rather than clamped: it means the observed
differences between risks are no larger than luck would produce, and the honest answer is a
credibility of zero.

### Underwriting — `Underwriting/`

Declarative rules producing accept, load, refer or decline, arbitrated by severity.

**Every rule runs, always.** Stopping at the first decline halves the work and produces a
decision saying "declined: excluded trade" when the risk was also outside authority, in flood
zone 3 with no defences, and had five claims in three years. The broker fixes one thing,
resubmits, and is declined again for the next reason down. Collecting every finding is the
difference between a rule engine and a chain of if statements.

A rule that cannot see the data it needs returns a *referral*, not an acceptance. It has not
approved the risk; it has failed to consider it.

### Reinsurance — `Reinsurance/`

Quota share, surplus share, per-risk and per-occurrence excess of loss with reinstatements, and
aggregate stop loss — stacked into a programme and applied in order, each treaty seeing what the
one before it left.

The order is part of the contract. A quota share cedes its share of the original loss and the
layers then attach to the retention; reversing them produces recoveries that are wrong in both
treaties at once and a total that still looks plausible. There is a test showing the same claim
producing two different net figures under the two orders.

Reinstatements are modelled properly — pro rata to amount, capping the annual recovery at
`(n+1)` limits — because a layer without them overstates the protection in exactly the years it
was bought for.

### Reserving — `Reserving/`

Chain ladder, Mack's standard error, Bornhuetter-Ferguson, Cape Cod, tail factors.

Mack's total is **not** the square root of the sum of the squares. The accident years share
their estimated development factors, so their errors move together, and the cross terms add
about fifteen per cent on the standard triangle. Adding the years in quadrature — the obvious
thing to do — understates the uncertainty of the total.

## Three bugs worth writing down

**Panjer's guard fired, and it was right.** The lattice-sizing heuristic used a multiple of the
standard deviation, which understates the reach exactly when the severity is heavy-tailed and
the tail is what was being asked about. The first fix — grow the lattice until the probability
is captured — was worse: the recursion is quadratic in the lattice size, so each doubling
quadruples the work, and a Pareto tail turned a fast calculation into one that never finished.
The real fix was to size it once from the severity's own quantile function and refuse
immediately when that is not computable, saying what to do instead.

**The reported uncertainty on the 99.5th percentile was larger than the percentile.** The
density estimate behind the quantile standard error used a fixed half-per-cent window, which at
p = 0.995 reaches past the last observation; the finite difference then picked up the single
worst simulated year and the density came out near zero. An alarming number, produced entirely
by the estimator, in exactly the tail somebody was asking about.

**Default interface members were the wrong tool.** `LayerExpectedValue` and friends started as
defaults on `ISeverityDistribution`, which meant a caller holding a `Pareto` had to cast it to
something else before asking for a layer cost. They are extension methods now.

Of the test failures during the build, most were my own premises rather than the code: `2611.33`
is `log Γ(501)` and not `log Γ(500)`; `34,358,090` is the Taylor–Ashe triangle's *reported*
total and not its ultimate; a 3,000,000 claim happens to give the same net figure under both
reinsurance stacking orders, so it demonstrates nothing.

## Running it

```bash
dotnet test                                   # 127 tests
dotnet run --project src/Cedent.Cli -c Release -- demo
```

Commands: `rate`, `underwrite`, `simulate`, `reinsure`, `reserve`, `demo`.

## Layout

```
src/Cedent/
  Numerics/       special functions, xoshiro256** with reproducible streams
  Distributions/  severity and frequency laws, with closed forms
  Risk/           collective risk model, layered severity, Panjer recursion
  Simulation/     Monte Carlo engine, loss distributions, risk measures
  Rating/         rating plans, factors, premium build-up, credibility
  Underwriting/   declarative rules, decisions, portfolio reports
  Reinsurance/    treaties and programmes
  Reserving/      triangles, chain ladder, Mack, Bornhuetter-Ferguson, Cape Cod
src/Cedent.Cli/   a worked example of all of it on one book
tests/
```

28 files, about 7,950 lines including tests. .NET 10, no runtime dependencies.
