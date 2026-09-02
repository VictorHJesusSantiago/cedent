<div align="center">

**🌐 Choose Language / Selecione o Idioma / Elija el Idioma**

[![🇺🇸 English](https://img.shields.io/badge/🇺🇸%20English-README.md-005CA5?style=for-the-badge)](README.md)&nbsp;&nbsp;&nbsp;[![🇧🇷 Português](https://img.shields.io/badge/🇧🇷%20Português-README__PT.md-009C3B?style=for-the-badge)](README_PT.md)&nbsp;&nbsp;&nbsp;[![🇪🇸 Español](https://img.shields.io/badge/🇪🇸%20Español-Actual-C60B1E?style=for-the-badge)](README_ES.md)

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
  Motor actuarial para seguros generales — construido desde las distribuciones
```

---

[![C#](https://img.shields.io/badge/C%23-13-68217A?style=for-the-badge&logo=csharp&logoColor=white)](https://dotnet.microsoft.com/)
[![.NET](https://img.shields.io/badge/.NET-10-512BD4?style=for-the-badge&logo=dotnet&logoColor=white)](https://dotnet.microsoft.com/)
[![xUnit](https://img.shields.io/badge/xUnit-2.9.3-C64322?style=for-the-badge&logo=xunit&logoColor=white)]()
[![Dependencias](https://img.shields.io/badge/Dependencias%20de%20Runtime-0-10B981?style=for-the-badge&logo=clean-translate&logoColor=white)]()
[![Dominio](https://img.shields.io/badge/Dominio-Seguros%20Generales-FF6B35?style=for-the-badge&logo=pricetag&logoColor=white)]()
[![Estado](https://img.shields.io/badge/Estado-Sólido-10B981?style=for-the-badge&logo=checkmarx&logoColor=white)]()

<br/>

> **Cada función especial, cada generador de aleatoriedad, cada ley de severidad y frecuencia,
> y las formas cerradas que las cargan — todo en este repositorio, porque son la cosa que se está construyendo.**
> Sin dependencias fuera del framework de pruebas. Cada número se verifica contra algo que no es él mismo:
> la simulación contra la recursión de Panjer, cada valor esperado limitado contra una integración numérica de su
> propia función de supervivencia.

<br/>

![Archivos](https://img.shields.io/badge/Archivos%20Fuente-28-512BD4?style=flat-square)
![Líneas](https://img.shields.io/badge/L%C3%ADneas%20incl.%20tests-~7%2C950-10B981?style=flat-square)
![Pruebas](https://img.shields.io/badge/Pruebas-127-8B5CF6?style=flat-square)
![Leyes de Severidad](https://img.shields.io/badge/Leyes%20de%20Severidad-6-FCC624?style=flat-square)
![Leyes de Frecuencia](https://img.shields.io/badge/Leyes%20de%20Frecuencia-3-3DDC84?style=flat-square)
![RNG](https://img.shields.io/badge/RNG-xoshiro256**-FF6B35?style=flat-square)

</div>

---

## 📑 Índice

<details>
<summary>▶️ <strong>Haz clic para expandir / contraer esta sección</strong></summary>

<table>
<tr>
<td valign="top" width="50%">

**🏗️ Sistema**
- [Visión General](#-visión-general)
- [Arquitectura del Sistema](#-arquitectura-del-sistema)
- [Stack Tecnológica](#-stack-tecnológica)
- [Patrones de Diseño](#-patrones-de-diseño-aplicados)
- [Estructura del Proyecto](#-estructura-del-proyecto)

**📦 Módulos**
- [Numerics — Funciones Especiales](#-numerics--funciones-especiales)
- [Distributions — Modelos de Riesgo](#-distributions--modelos-de-riesgo)
- [Risk — Modelo Colectivo](#-risk--modelo-colectivo)
- [Simulation — Monte Carlo](#-simulation--monte-carlo)
- [Rating — Primas & Credibilidad](#-rating--primas--credibilidad)
- [Underwriting — Decisiones](#-underwriting--decisiones)
- [Reinsurance — Tratados](#-reinsurance--tratados)
- [Reserving — IBNR](#-reserving--ibnr)

</td>
<td valign="top" width="50%">

**💼 Negocio**
- [Reglas de Negocio](#-reglas-de-negocio)
- [Requisitos Funcionales](#-requisitos-funcionales)
- [Requisitos No Funcionales](#-requisitos-no-funcionales)

**📐 Diseño**
- [Modelo de Datos](#-modelo-de-datos)
- [Flujos del Sistema](#-flujos-del-sistema)

**🔐 Seguridad & Operación**
- [Seguridad](#-seguridad)
- [Instalación & Ejecución](#-instalación--ejecución)
- [Pruebas Automatizadas](#-pruebas-automatizadas)
- [Métricas & Monitoreo](#-métricas--monitoreo)
- [Limitaciones Conocidas](#-limitaciones-conocidas)

</td>
</tr>
</table>

---

</details>

## 🌟 Visión General

<details>
<summary>▶️ <strong>Haz clic para expandir / contraer esta sección</strong></summary>

**Cedent** es un motor actuarial para **seguros generales**: modelos de riesgo, simulación Monte Carlo de siniestros, un motor de tarificación de pólizas, un motor de reglas de suscripción, cálculo de tratados de reaseguro y reservas IBNR — escrito desde las distribuciones.

Como las funciones especiales, el generador de aleatoriedad, cada ley de severidad y frecuencia y cada forma cerrada que las carga *son* la cosa que se está construyendo, todo vive explícitamente en este repositorio. No hay dependencias fuera del framework de pruebas.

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

Dos columnas, dos algoritmos totalmente diferentes: la izquierda es medio millón de años simulados; la derecha es la **recursión de Panjer**, que calcula la distribución de la pérdida agregada exactamente y no sortea ningún número al azar.

### 🎯 Objetivos del Sistema

| Objetivo | Descripción |
|----------|-------------|
| 🧮 **Sobrevive a un auditor** | Cada número se verifica contra algo que no es él mismo |
| 🔬 **Construido desde las distribuciones** | Funciones especiales, RNG y leyes son ciudadanos de primera clase, no plomería |
| ⚖️ **Exacto donde se puede** | Formas cerradas y recursión de Panjer en vez de solo simulación |
| 🚫 **Cero dependencias de runtime** | El motor, las leyes y las formas cerradas son el producto |
| 🔁 **Reproducibilidad regulatoria** | Ejecuciones paralelas y seriales coinciden hasta el último dígito |

---

</details>

## 🏗️ Arquitectura del Sistema

<details>
<summary>▶️ <strong>Haz clic para expandir / contraer esta sección</strong></summary>

### Mapa de Módulos

```mermaid
flowchart TD
    SUBGRAPH[Numerics<br/>funciones especiales · xoshiro256**]
    DIST[Distributions<br/>severidad · frecuencia · formas cerradas]
    RISK[Risk<br/>modelo colectivo · severidad en capas · Panjer]
    SIM[Simulation<br/>Monte Carlo · distribuciones de pérdida · medidas de riesgo]
    RATE[Rating<br/>planes · factores · credibilidad]
    UND[Underwriting<br/>reglas declarativas · decisiones]
    REIN[Reinsurance<br/>tratados · programas]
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
> `Underwriting` depende solo de las distribuciones: la tarificación y la credibilidad viven sobre los mismos modelos de riesgo. Cada módulo es un namespace C# más sus pruebas.

### Severidad en Capas — un Decorator

```mermaid
flowchart LR
    RAW["severidad Pareto"] -->|"franquicia d"| LOW["LayeredSeverity"]
    LOW -->|"límite u"| LAY["exceso E[min(X,u)] - E[min(X,d)]"]
    LAY --> P["recursión de Panjer"]
    LAY --> S["simulación"]
    LAY --> R["motor de tarificación"]
```

La recursión de Panjer, la simulación y el motor de tarificación trabajan todos sobre un riesgo en capas sin saber que lo es.

---

</details>

## 🛠️ Stack Tecnológica

<details>
<summary>▶️ <strong>Haz clic para expandir / contraer esta sección</strong></summary>

| Capa | Tecnología | Propósito |
|------|-----------|-----------|
| 🧠 **Lenguaje** | C# 13 / .NET 10 | Todo el motor |
| 🧪 **Pruebas** | xUnit 2.9.3 + Microsoft.NET.Test.Sdk 17.14.1 | La única dependencia externa |
| 🎲 **RNG** | xoshiro256** sembrado vía SplitMix64 | Flujos reproducibles por ensayo |
| 📚 **Numerics** | Implementación propia | `erf`, `Φ`, `Φ⁻¹`, `Γ`, beta incompleta — sin librería matemática externa |
| 🖥️ **CLI** | C# `src/Cedent.Cli` | `rate`, `underwrite`, `simulate`, `reinsure`, `reserve`, `demo` |
| 🗄️ **Persistencia** | Modelo solo en memoria | Sin base de datos, sin I/O externo |

---

</details>

## 📐 Patrones de Diseño Aplicados

<details>
<summary>▶️ <strong>Haz clic para expandir / contraer esta sección</strong></summary>

| Patrón | Dónde | Justificación |
|--------|-------|---------------|
| 🧱 **Decorator** | `LayeredSeverity` envuelve una severidad con franquicia + límite | La recursión, la simulación y la tarificación no saben que fijan el precio de un exceso |
| 🔁 **Estrategia en métodos de extensión** | `LayerExpectedValue` y amigos | Los miembros predeterminados de interfaz forzaban a convertir un `Pareto` para pedir el costo de una capa |
| 🧮 **Referencia exacta (Panjer)** | Distribución de la pérdida agregada | Valida la simulación contra un algoritmo que no sortea números |
| 🎲 **Flujos sembrados por ensayo** | Simulación | La respuesta nunca depende del número de threads ni del horario |
| 📜 **Reglas declarativas** | Underwriting | Reglas como datos, arbitradas por severidad; cada regla siempre corre |
| 🧩 **Tratados apilados** | Reinsurance | Cada tratado ve lo que el anterior dejó — el orden es parte del contrato |

---

</details>

## 📁 Estructura del Proyecto

<details>
<summary>▶️ <strong>Haz clic para expandir / contraer esta sección</strong></summary>

```
cedent/
│
├── 📂 src/
│   ├── 📂 Cedent/                   # el motor (28 archivos, ~7,950 líneas incl. tests)
│   │   ├── 📂 Numerics/             # funciones especiales, xoshiro256** reproducible
│   │   ├── 📂 Distributions/        # leyes de severidad & frecuencia, formas cerradas
│   │   ├── 📂 Risk/                 # modelo colectivo, severidad en capas, Panjer
│   │   ├── 📂 Simulation/           # Monte Carlo, distribuciones de pérdida, medidas de riesgo
│   │   ├── 📂 Rating/               # planes de tarifa, factores, construcción de prima, credibilidad
│   │   ├── 📂 Underwriting/         # reglas declarativas, decisiones, informes de cartera
│   │   ├── 📂 Reinsurance/          # tratados y programas
│   │   └── 📂 Reserving/            # triángulos, chain ladder, Mack, BF, Cape Cod
│   └── 📂 Cedent.Cli/               # ejemplo trabajado de todo sobre un libro
│
├── 📂 tests/Cedent.Tests/           # 127 pruebas xUnit
│
├── 📄 README.md                     # 🇺🇸 Inglés (principal)
├── 📄 README_PT.md                  # 🇧🇷 Portugués
└── 📄 README_ES.md                  # 🇪🇸 Español
```

---

</details>

## 📦 Módulos del Sistema

<details>
<summary>▶️ <strong>Haz clic para expandir / contraer esta sección</strong></summary>

### 📚 Numerics — Funciones Especiales

`erf`, la CDF normal `Φ` y su inversa, la función gamma, la beta incompleta — implementadas aquí, cada una verificada contra valores publicados. El RNG es xoshiro256** sembrado vía SplitMix64, organizado para que **la respuesta no dependa del número de threads**.

### 📊 Distributions — Modelos de Riesgo

Severidad: exponencial, lognormal, Pareto, gamma, Weibull, empírica. Frecuencia: Poisson, binomial negativa, binomial. Cada ley carga sus momentos, CDF, cuantil, muestreador y **valor esperado limitado** — `E[min(X, d)]`, la cantidad sobre la que casi todo aquí se construye, en forma cerrada para las seis leyes de severidad. Una franquicia, un límite de póliza, una capa de reaseguro y una franquicia pura son todos diferencias de dos LEVs.

El Pareto devuelve media *infinita* cuando `α ≤ 1` en vez de lanzar excepción — esa es la verdad sobre capas de responsabilidad y catástrofe, y una capa sobre tal riesgo todavía tiene un costo perfectamente finito, que es exactamente la razón por la que se puede escribir reaseguro sobre él.

### 🎱 Risk — Modelo Colectivo

Pérdida agregada de `S = X₁ + … + X_N`, `LayeredSeverity` como decorator y la **recursión de Panjer**, que produce la distribución exacta de la pérdida agregada sin números aleatorios.

### 🎲 Simulation — Monte Carlo

Flujos xoshiro256** por ensayo — cada ensayo sortea de su propio generador, derivado de la semilla de la ejecución y del índice del ensayo y de nada más, así que el ensayo 4.271 sortea los mismos números corra primero, último o en otra máquina. Value at risk, tail value at risk, períodos de retorno y un error estándar para cada uno.

### 💰 Rating — Primas & Credibilidad

Un plan multiplicativo del tipo que produce un GLM Poisson o gamma con log link, con una cotización que se explica paso a paso. La carga es una **división**: `office = (risk premium + fixed expense) / (1 − commission − expense − profit)`. También credibilidad de Bühlmann–Straub y de fluctuación limitada — la varianza negativa entre riesgos se reporta, no se sujeta: significa que las diferencias observadas no son mayores que el azar, y la respuesta honesta es una credibilidad de cero.

### 📋 Underwriting — Decisiones

Reglas declarativas que producen aceptar, cargar, referir o rechazar, arbitradas por severidad. **Cada regla corre, siempre** — detenerse en el primer rechazo esconde las demás razones. Una regla que no puede ver los datos que necesita devuelve una *referencia*, no una aceptación.

### 🔁 Reinsurance — Tratados

Quota share, surplus share, exceso de pérdida por riesgo y por ocurrencia con reinstatements, y stop loss agregado — apilados en un programa y aplicados en orden, cada tratado viendo lo que el anterior dejó. Los reinstatements son pro rata al monto, limitando la recuperación anual a `(n+1)` límites.

### 🗂️ Reserving — IBNR

Chain ladder, **error estándar de Mack** (no es la raíz cuadrada de la suma de los cuadrados — los años de accidente comparten sus factores de desarrollo estimados, y los términos cruzados suman alrededor del quince por ciento en el triángulo estándar), Bornhuetter–Ferguson, Cape Cod y factores de cola.

---

</details>

## 📋 Reglas de Negocio

<details>
<summary>▶️ <strong>Haz clic para expandir / contraer esta sección</strong></summary>

| # | Regla | Detalle |
|---|-------|---------|
| **BR-01** | La carga es una división | `(risk premium + fixed expense) / (1 − commission − expense − profit)`. Multiplicar por `1 + 0,32` en vez de dividir por `1 − 0,32` subcobra ~11% de la prima office |
| **BR-02** | La media infinita se reporta, no se lanza | Pareto con `α ≤ 1` no tiene media finita — pero una capa sobre él se tarifica igualmente en forma cerrada |
| **BR-03** | El orden de los tratados es parte del contrato | Quota share primero, luego las capas sobre la retención; invertirlo produce recuperaciones erróneas en ambos tratados y un total que todavía parece plausible |
| **BR-04** | Los reinstatements se modelan correctamente | Pro rata al monto, recuperación anual limitada a `(n+1)` límites — una capa sin ellos sobreestima la protección exactamente en los años para los que se compró |
| **BR-05** | Cada regla de suscripción corre, siempre | Recoger todos los hallazgos es la diferencia entre un motor de reglas y una cadena de `if` |
| **BR-06** | Dato faltante ⇒ referencia, no aceptación | Una regla que no ve sus datos no ha aprobado el riesgo — ha fallado en considerarlo |
| **BR-07** | La credibilidad negativa se reporta, no se sujeta | Significa que las diferencias observadas no son mayores que el azar; la credibilidad honesta es cero |
| **BR-08** | El total de Mack no es cuadratura | Los años de accidente comparten factores de desarrollo; sumarlos en cuadratura subestima la incertidumbre total |
| **BR-09** | La malla se niega cuando no puede ser honesta | Si el cuantil de la severidad no dimensiona la malla, dice qué hacer en vez de devolver una cola equivocada |

---

</details>

## ✨ Requisitos Funcionales

<details>
<summary>▶️ <strong>Haz clic para expandir / contraer esta sección</strong></summary>

| ID | Requisito | Prioridad | Estado |
|----|-----------|-----------|--------|
| **RF-01** | Seis leyes de severidad & tres de frecuencia con momentos, CDF, cuantil, muestreador y LEV en forma cerrada | 🔴 Alta | ✅ Implementado |
| **RF-02** | Recursión de Panjer para la distribución exacta de la pérdida agregada | 🔴 Alta | ✅ Implementado |
| **RF-03** | Motor Monte Carlo con flujos reproducibles por ensayo | 🔴 Alta | ✅ Implementado |
| **RF-04** | VaR, TVaR, períodos de retorno con errores estándar | 🔴 Alta | ✅ Implementado |
| **RF-05** | Plan de tarifa multiplicativo que se explica solo | 🔴 Alta | ✅ Implementado |
| **RF-06** | Carga por división y dos métodos de credibilidad | 🔴 Alta | ✅ Implementado |
| **RF-07** | Suscripción declarativa: aceptar / cargar / referir / rechazar | 🔴 Alta | ✅ Implementado |
| **RF-08** | Cinco tipos de tratado apilados en orden, con reinstatements | 🟡 Media | ✅ Implementado |
| **RF-09** | Chain ladder, Mack, Bornhuetter–Ferguson, Cape Cod, factores de cola | 🟡 Media | ✅ Implementado |
| **RF-10** | Comandos CLI: `rate`, `underwrite`, `simulate`, `reinsure`, `reserve`, `demo` | 🟡 Media | ✅ Implementado |
| **RF-11** | Cada cantidad verificada contra un método independiente | 🔴 Alta | ✅ Implementado |

---

</details>

## ⚙️ Requisitos No Funcionales

<details>
<summary>▶️ <strong>Haz clic para expandir / contraer esta sección</strong></summary>

| ID | Categoría | Requisito | Meta |
|----|-----------|-----------|------|
| **RNF-01** | 🔁 Determinismo | Ejecuciones paralelas y seriales coinciden | Hasta el último dígito (asegurado por prueba) |
| **RNF-02** | 🔍 Auditabilidad | Cada prima derivable paso a paso | Cotización lista para regulador y corredor |
| **RNF-03** | 🚫 Dependencias | Dependencias de runtime fuera del motor | Cero |
| **RNF-04** | ⚖️ Corrección | Todo verificado contra un método independiente | Panjer, integración numérica, valores publicados |
| **RNF-05** | ⚡ Rendimiento | La recursión de Panjer sigue siendo viable | Malla dimensionada por el propio cuantil de la severidad |
| **RNF-06** | 🧱 Honestidad ante fallo | Rechazar con instrucciones, nunca inventar un número | Malla, decisiones por referencia, credibilidad negativa |

---

</details>

## 🗄️ Modelo de Datos

<details>
<summary>▶️ <strong>Haz clic para expandir / contraer esta sección</strong></summary>

> [!NOTE]
> Cedent es un motor de cómputo en memoria: sin capa de persistencia. Su "modelo de datos" es la familia de tipos matemáticos y de cartera.

### Tipos Centrales

```mermaid
erDiagram
    DISTRIBUTION ||--o{ SEVERITY : "seis leyes"
    DISTRIBUTION ||--o{ FREQUENCY : "tres leyes"
    SEVERITY }o--o{ LEV : "forma cerrada E[min(X,d)]"
    LEV }o--o{ LAYER : "franquicia / límite / franquicia pura"
    FREQUENCY ||--o{ COLLECTIVE : "agregado S = X1+...+XN"
    SEVERITY ||--o{ COLLECTIVE : ""
    COLLECTIVE ||--o{ PANJER : "distribución exacta"
    COLLECTIVE ||--o{ SIMULATION : "flujos por ensayo"
    TREATY }o--o{ PROGRAMME : "apilados en orden"
    RESERVING ||--o{ TRIANGLE : "chain ladder / Mack / BF / Cape Cod"
```

| Tipo | Rol |
|------|-----|
| `ISeverityDistribution` no es el patrón | `LayerExpectedValue` etc. son métodos de extensión |
| `LayeredSeverity` | Transformación franquicia-y-límite como decorator |
| `CollectiveRiskModel` | Frecuencia + severidad → distribución de la pérdida agregada |
| `RatingPlan` | Factores multiplicativos, derivación de la cotización |
| `UnderwritingRule` | Decisión declarativa, arbitrada por severidad |
| `Treaty` / `Programme` | Contratos de reaseguro apilados, aplicados en orden |
| `Triangle` | Datos de desarrollo pagados/incorridos para reservas |

---

</details>

## 🔄 Flujos del Sistema

<details>
<summary>▶️ <strong>Haz clic para expandir / contraer esta sección</strong></summary>

### Flujo de Simulación

```mermaid
flowchart TD
    A([semilla + índice del ensayo]) --> B[flujo xoshiro256** por ensayo]
    B --> C[sortear conteo de siniestros N]
    C --> D[sortear severidades X1..Xn]
    D --> E[sumar en el año agregado S]
    E --> F{¿todo el medio millón de ensayos?}
    F -->|no| B
    F -->|sí| G[distribución empírica de pérdida]
    G --> H[VaR / TVaR / períodos de retorno / errores estándar]
    H --> I[comparar con Panjer exacto]
```

### Flujo del Programa de Reaseguro

```mermaid
flowchart TD
    A([pérdida original]) --> B[quota share cede su parte]
    B --> C[las capas XoL se adhieren a la retención]
    C --> D[stop loss agregado sobre el resto]
    D --> E[pérdida neta retenida]
    E --> F{segundo orden de apilado}
    F -->|misma pérdida| G[las recuperaciones difieren — el orden es contractual]
```

### Flujo de Decisión de Suscripción

```mermaid
flowchart TD
    A([envío del riesgo]) --> B[correr TODAS las reglas]
    B --> C{¿dato faltante?}
    C -->|sí| D[REFERIR — no aprobado]
    C -->|no| E[recoger todos los hallazgos]
    E --> F[arbitrar por severidad: aceptar / cargar / referir / rechazar]
```

---

</details>

## 🔐 Seguridad

<details>
<summary>▶️ <strong>Haz clic para expandir / contraer esta sección</strong></summary>

### Controles Implementados

| Control | Implementación | Efecto |
|---------|---------------|--------|
| 🧮 **Integridad numérica** | Cada salida verificada contra un método independiente | Un número equivocado pero plausible se atrapa, no se entrega |
| 🔢 **Procedencia de la aleatoriedad** | Semilla + índice del ensayo → flujo determinístico | Resultados reproducibles entre máquinas y conteos de threads |
| 📉 **Fallas honestas** | Negativa de la malla, credibilidad negativa, referencias | Sin precisión inventada en colas o decisiones |
| 🚫 **Cero superficie de ataque** | Sin I/O de red, sin base de datos, sin llamadas externas | Nada que atacar más allá de un CLI sobre stdin/stdout |

### Limitaciones de Seguridad Conocidas

| Limitación | Riesgo | Camino de mitigación |
|------------|--------|----------------------|
| 🖥️ **Solo CLI de consola** | Los resultados se calculan localmente por quien ejecuta | Empaquetar como servicio/capa de informes para cargas compartidas |
| 📄 **Sin capa de validación de datos** | Entradas de triángulo malformadas podrían producir reservas engañosas | Agregar validación de esquema en las entradas de cartera/triángulo |

---

</details>

## 🚀 Instalación & Ejecución

<details>
<summary>▶️ <strong>Haz clic para expandir / contraer esta sección</strong></summary>

### Requisitos Previos

```bash
dotnet --version    # SDK .NET 10
```

### Ejecutar las pruebas

```bash
dotnet test                                   # 127 pruebas
```

### Ejecutar la demo

```bash
dotnet run --project src/Cedent.Cli -c Release -- demo
```

### Comandos CLI

| Comando | Qué hace |
|---------|----------|
| `rate` | Construcción de prima sobre una cartera |
| `underwrite` | Decisión sobre un envío |
| `simulate` | Distribución de pérdida Monte Carlo vs. Panjer exacto |
| `reinsure` | Recuperaciones del programa y posiciones netas |
| `reserve` | Chain ladder / Mack / BF / Cape Cod sobre un triángulo |
| `demo` | Ejemplo trabajado de todo sobre un libro |

---

</details>

## 🧪 Pruebas Automatizadas

<details>
<summary>▶️ <strong>Haz clic para expandir / contraer esta sección</strong></summary>

> [!IMPORTANT]
> Todo se verifica contra algo que no es él mismo. Un motor de pérdida Monte Carlo es muy fácil de escribir de un modo sutilmente incorrecto — así que la mayor parte del trabajo aquí fue organizar que siempre exista un árbitro independiente.

| Qué | Verificado Contra |
| --- | --- |
| La simulación | Recursión de Panjer — exacta, determinística, sin números aleatorios |
| Cada valor esperado limitado | Integración numérica de la propia función de supervivencia de esa distribución |
| Momentos compuestos | `Var[S] = E[N]Var[X] + Var[N]E[X]²`; para Poisson compuesta, `λE[X²]` |
| Error estándar de Mack | Los 2,447,095 publicados para el triángulo de Taylor–Ashe |
| El chain ladder | Los 18,680,856 publicados para el mismo |
| Exceso de pérdida por riesgo | `E[N] × E[capa]`, ambos en forma cerrada |
| Las funciones especiales | Valores publicados para `erf`, `Φ`, `Φ⁻¹`, `Γ`, la beta incompleta |

### Tres Bugs Que Vale la Pena Escribir

| # | Qué salió mal | La corrección |
|---|----------------|---------------|
| 🐛 1 | La heurística de malla de Panjer subestimaba el alcance de colas pesadas; la corrección "crecer hasta capturar" era cuadrática y nunca terminaba | Dimensionar la malla una vez desde el propio cuantil de la severidad; negarse de inmediato cuando no se puede computar, diciendo qué hacer en su lugar |
| 🐛 2 | El error estándar reportado en el percentil 99,5 era mayor que el percentil — una ventana fija de medio por ciento alcanzaba más allá de la última observación | Usar una estimación de densidad adecuada en la diferencia finita |
| 🐛 3 | Los miembros predeterminados de interfaz forzaban convertir un `Pareto` para pedir el costo de una capa | `LayerExpectedValue` y amigos ahora son métodos de extensión |

`dotnet test` ejecuta **127 pruebas**; varias fallas durante el build eran premisas equivocadas en las propias pruebas del autor, no en el código.

---

</details>

## 📊 Métricas & Monitoreo

<details>
<summary>▶️ <strong>Haz clic para expandir / contraer esta sección</strong></summary>

| Métrica | Valor |
|---------|-------|
| Archivos fuente (motor y pruebas) | 28 |
| Líneas incluyendo pruebas | ~7,950 |
| Pruebas | 127 |
| Leyes de severidad (LEV en forma cerrada) | 6 |
| Leyes de frecuencia | 3 |
| Tipos de tratado | 5 + stop loss agregado |
| Dependencias de runtime | 0 |
| Framework objetivo | .NET 10 |
| RNG | xoshiro256** → SplitMix64 |
| Escala de la simulación | 500,000 años simulados |

### Comandos de Diagnóstico

```bash
dotnet test
dotnet run --project src/Cedent.Cli -c Release -- demo
```

---

</details>

## ⚠️ Limitaciones Conocidas

<details>
<summary>▶️ <strong>Haz clic para expandir / contraer esta sección</strong></summary>

| Categoría | Problema | Estado |
|-----------|----------|--------|
| 🖥️ **Solo consola** | Sin API HTTP, capa de servicio ni frontend de informes | ⚠️ Fuera de alcance — es un motor de cómputo |
| 🗄️ **Modelo en memoria** | Las carteras y triángulos se construyen en código, no se cargan desde archivos | ⚠️ Trabajo futuro — importadores/exportadores |
| 🌀 **Malla de cola pesada** | Panjer en colas Pareto extremas todavía puede exceder mallas viables | ⚠️ Se niega honestamente con instrucciones |
| 📊 **Escala de una máquina** | La simulación de medio millón de ensayos corre en un proceso | ⚠️ Trabajo futuro — ensayos distribuidos (los flujos ya son reproducibles por ensayo) |

</details>

---

<div align="center">

---

### 📊 Cedent

*Un motor actuarial, construido desde las distribuciones.*

[![C#](https://img.shields.io/badge/Powered%20by-C%23%20%2F%20.NET%2010-68217A?style=flat-square&logo=csharp&logoColor=white)]()
[![xUnit](https://img.shields.io/badge/Probado%20con-xUnit%20127%20pruebas-C64322?style=flat-square&logo=xunit&logoColor=white)]()
[![Zero Deps](https://img.shields.io/badge/Cero%20Dependencias%20de%20Runtime-10B981?style=flat-square)]()

<br/>

```
"Cada número se verifica contra algo que no es él mismo."
```

</div>