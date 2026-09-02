<div align="center">

**🌐 Choose Language / Selecione o Idioma / Elija el Idioma**

[![🇺🇸 English](https://img.shields.io/badge/🇺🇸%20English-README.md-005CA5?style=for-the-badge)](README.md)&nbsp;&nbsp;&nbsp;[![🇧🇷 Português](https://img.shields.io/badge/🇧🇷%20Português-Atual-009C3B?style=for-the-badge)](README_PT.md)&nbsp;&nbsp;&nbsp;[![🇪🇸 Español](https://img.shields.io/badge/🇪🇸%20Español-README__ES.md-C60B1E?style=for-the-badge)](README_ES.md)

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
   Motor atuarial para seguros gerais — construído a partir das distribuições
```

---

[![C#](https://img.shields.io/badge/C%23-13-68217A?style=for-the-badge&logo=csharp&logoColor=white)](https://dotnet.microsoft.com/)
[![.NET](https://img.shields.io/badge/.NET-10-512BD4?style=for-the-badge&logo=dotnet&logoColor=white)](https://dotnet.microsoft.com/)
[![xUnit](https://img.shields.io/badge/xUnit-2.9.3-C64322?style=for-the-badge&logo=xunit&logoColor=white)]()
[![Dependências](https://img.shields.io/badge/Dependências%20de%20Runtime-0-10B981?style=for-the-badge&logo=clean-translate&logoColor=white)]()
[![Domínio](https://img.shields.io/badge/Domínio-Seguros%20Gerais-FF6B35?style=for-the-badge&logo=pricetag&logoColor=white)]()
[![Status](https://img.shields.io/badge/Status-Sólido-10B981?style=for-the-badge&logo=checkmarx&logoColor=white)]()

<br/>

> **Toda função especial, todo gerador de aleatoriedade, toda lei de severidade e frequência,
> e as formas fechadas que as carregam — tudo neste repositório, porque são a coisa sendo construída.**
> Sem dependências fora do framework de teste. Todo número é conferido contra algo que não é ele mesmo:
> a simulação contra a recursão de Panjer, cada valor esperado limitado contra uma integração numérica da
> própria função de sobrevivência.

<br/>

![Arquivos](https://img.shields.io/badge/Arquivos%20Fonte-28-512BD4?style=flat-square)
![Linhas](https://img.shields.io/badge/Linhas%20incl.%20testes-~7%2C950-10B981?style=flat-square)
![Testes](https://img.shields.io/badge/Testes-127-8B5CF6?style=flat-square)
![Leis de Severidade](https://img.shields.io/badge/Leis%20de%20Severidade-6-FCC624?style=flat-square)
![Leis de Frequência](https://img.shields.io/badge/Leis%20de%20Frequência-3-3DDC84?style=flat-square)
![RNG](https://img.shields.io/badge/RNG-xoshiro256**-FF6B35?style=flat-square)

</div>

---

## 📑 Índice

<details>
<summary>▶️ <strong>Clique para expandir / recolher esta seção</strong></summary>

<table>
<tr>
<td valign="top" width="50%">

**🏗️ Sistema**
- [Visão Geral](#-visão-geral)
- [Arquitetura do Sistema](#-arquitetura-do-sistema)
- [Stack Tecnológica](#-stack-tecnológica)
- [Padrões de Projeto](#-padrões-de-projeto-aplicados)
- [Estrutura do Projeto](#-estrutura-do-projeto)

**📦 Módulos**
- [Numerics — Funções Especiais](#-numerics--funções-especiais)
- [Distributions — Modelos de Risco](#-distributions--modelos-de-risco)
- [Risk — Modelo Coletivo](#-risk--modelo-coletivo)
- [Simulation — Monte Carlo](#-simulation--monte-carlo)
- [Rating — Prêmios & Credibilidade](#-rating--prêmios--credibilidade)
- [Underwriting — Decisões](#-underwriting--decisões)
- [Reinsurance — Tratados](#-reinsurance--tratados)
- [Reserving — IBNR](#-reserving--ibnr)

</td>
<td valign="top" width="50%">

**💼 Negócio**
- [Regras de Negócio](#-regras-de-negócio)
- [Requisitos Funcionais](#-requisitos-funcionais)
- [Requisitos Não Funcionais](#-requisitos-não-funcionais)

**📐 Design**
- [Modelo de Dados](#-modelo-de-dados)
- [Fluxos do Sistema](#-fluxos-do-sistema)

**🔐 Segurança & Operação**
- [Segurança](#-segurança)
- [Instalação & Execução](#-instalação--execução)
- [Testes Automatizados](#-testes-automatizados)
- [Métricas & Monitoramento](#-métricas--monitoramento)
- [Limitações Conhecidas](#-limitações-conhecidas)

</td>
</tr>
</table>

---

</details>

## 🌟 Visão Geral

<details>
<summary>▶️ <strong>Clique para expandir / recolher esta seção</strong></summary>

**Cedent** é um motor atuarial para **seguros gerais**: modelos de risco, simulação Monte Carlo de sinistros, um motor de rateio (pricing) de apólices, um motor de regras de subscrição, cálculo de tratados de resseguro e reservas IBNR — escrito a partir das distribuições.

Como as funções especiais, o gerador de aleatoriedade, cada lei de severidade e frequência e cada forma fechada que as carrega *são* a coisa sendo construída, tudo isso vive explicitamente neste repositório. Não há dependências fora do framework de teste.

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

Duas colunas, dois algoritmos inteiramente diferentes: a esquerda é meio milhão de anos simulados; a direita é a **recursão de Panjer**, que calcula a distribuição da perda agregada exatamente e não sorteia número aleatório algum.

### 🎯 Objetivos do Sistema

| Objetivo | Descrição |
|----------|-----------|
| 🧮 **Sobrevive a um auditor** | Todo número é conferido contra algo que não é ele mesmo |
| 🔬 **Construído a partir das distribuições** | Funções especiais, RNG e leis são cidadãos de primeira classe, não encanamento |
| ⚖️ **Exato onde dá para ser** | Formas fechadas e recursão de Panjer em vez de só simulação |
| 🚫 **Zero dependências de runtime** | O motor, as leis e as formas fechadas são o produto |
| 🔁 **Reprodutibilidade regulatória** | Execuções paralelas e seriais concordam até o último dígito |

---

</details>

## 🏗️ Arquitetura do Sistema

<details>
<summary>▶️ <strong>Clique para expandir / recolher esta seção</strong></summary>

### Mapa de Módulos

```mermaid
flowchart TD
    SUBGRAPH[Numerics<br/>funções especiais · xoshiro256**]
    DIST[Distributions<br/>severidade · frequência · formas fechadas]
    RISK[Risk<br/>modelo coletivo · severidade em camadas · Panjer]
    SIM[Simulation<br/>Monte Carlo · distribuições de perda · medidas de risco]
    RATE[Rating<br/>planos · fatores · credibilidade]
    UND[Underwriting<br/>regras declarativas · decisões]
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
> `Underwriting` depende apenas das distribuições: rateio e credibilidade vivem sobre os mesmos modelos de risco. Cada módulo é um namespace C# mais seus testes.

### Severidade em Camadas — um Decorator

```mermaid
flowchart LR
    RAW["severidade Pareto"] -->|"franquia d"| LOW["LayeredSeverity"]
    LOW -->|"limite u"| LAY["excesso E[min(X,u)] - E[min(X,d)]"]
    LAY --> P["recursão de Panjer"]
    LAY --> S["simulação"]
    LAY --> R["motor de rateio"]
```

A recursão de Panjer, a simulação e o motor de rateio trabalham todos sobre um risco em camadas sem saber que ele é um.

---

</details>

## 🛠️ Stack Tecnológica

<details>
<summary>▶️ <strong>Clique para expandir / recolher esta seção</strong></summary>

| Camada | Tecnologia | Propósito |
|--------|-----------|-----------|
| 🧠 **Linguagem** | C# 13 / .NET 10 | O motor inteiro |
| 🧪 **Testes** | xUnit 2.9.3 + Microsoft.NET.Test.Sdk 17.14.1 | A única dependência externa |
| 🎲 **RNG** | xoshiro256** seedado via SplitMix64 | Fluxos reproduzíveis por tentativa |
| 📚 **Numerics** | Implementação própria | `erf`, `Φ`, `Φ⁻¹`, `Γ`, beta incompleta — sem biblioteca de matemática externa |
| 🖥️ **CLI** | C# `src/Cedent.Cli` | `rate`, `underwrite`, `simulate`, `reinsure`, `reserve`, `demo` |
| 🗄️ **Persistência** | Modelo só em memória | Sem banco, sem I/O externo |

---

</details>

## 📐 Padrões de Projeto Aplicados

<details>
<summary>▶️ <strong>Clique para expandir / recolher esta seção</strong></summary>

| Padrão | Onde | Justificativa |
|--------|------|---------------|
| 🧱 **Decorator** | `LayeredSeverity` embrulha uma severidade com franquia + limite | A recursão, a simulação e o rateio não sabem que precificam um excesso |
| 🔁 **Estratégia em métodos de extensão** | `LayerExpectedValue` e amigos | Membros padrão de interface forçavam caller a converter um `Pareto` para pedir custo de camada |
| 🧮 **Referência exata (Panjer)** | Distribuição da perda agregada | Valida a simulação contra um algoritmo que não sorteia números |
| 🎲 **Fluxos seedados por tentativa** | Simulação | A resposta nunca depende do número de threads ou do cronograma |
| 📜 **Regras declarativas** | Underwriting | Regras como dados, arbitradas por severidade, toda regra sempre roda |
| 🧩 **Tratados empilhados** | Reinsurance | Cada tratado vê o que o anterior deixou — a ordem é parte do contrato |

---

</details>

## 📁 Estrutura do Projeto

<details>
<summary>▶️ <strong>Clique para expandir / recolher esta seção</strong></summary>

```
cedent/
│
├── 📂 src/
│   ├── 📂 Cedent/                   # o motor (28 arquivos, ~7.950 linhas incl. testes)
│   │   ├── 📂 Numerics/             # funções especiais, xoshiro256** reproduzível
│   │   ├── 📂 Distributions/        # leis de severidade & frequência, formas fechadas
│   │   ├── 📂 Risk/                 # modelo coletivo, severidade em camadas, Panjer
│   │   ├── 📂 Simulation/           # Monte Carlo, distribuições de perda, medidas de risco
│   │   ├── 📂 Rating/               # planos de rateio, fatores, build-up de prêmio, credibilidade
│   │   ├── 📂 Underwriting/         # regras declarativas, decisões, relatórios de carteira
│   │   ├── 📂 Reinsurance/          # tratados e programas
│   │   └── 📂 Reserving/            # triângulos, chain ladder, Mack, BF, Cape Cod
│   └── 📂 Cedent.Cli/               # exemplo trabalhado de tudo sobre um livro
│
├── 📂 tests/Cedent.Tests/           # 127 testes xUnit
│
├── 📄 README.md                     # 🇺🇸 Inglês (principal)
├── 📄 README_PT.md                  # 🇧🇷 Português
└── 📄 README_ES.md                  # 🇪🇸 Espanhol
```

---

</details>

## 📦 Módulos do Sistema

<details>
<summary>▶️ <strong>Clique para expandir / recolher esta seção</strong></summary>

### 📚 Numerics — Funções Especiais

`erf`, a CDF normal `Φ` e sua inversa, a função gama, a beta incompleta — implementadas aqui, cada uma conferida contra valores publicados. O RNG é xoshiro256** seedado via SplitMix64, arranjado para que **a resposta não dependa do número de threads**.

### 📊 Distributions — Modelos de Risco

Severidade: exponencial, lognormal, Pareto, gama, Weibull, empírica. Frequência: Poisson, binomial negativa, binomial. Cada lei carrega seus momentos, CDF, quantil, amostrador e **valor esperado limitado** — `E[min(X, d)]`, a quantidade em que quase tudo aqui é construído, em forma fechada para as seis leis de severidade. Uma franquia, um limite de apólice, uma camada de resseguro e uma franquia são todos diferenças de dois LEVs.

O Pareto retorna média *infinita* quando `α ≤ 1` em vez de lançar exceção — essa é a verdade sobre camadas de responsabilidade e catástrofe, e uma camada sobre tal risco ainda tem custo perfeitamente finito, que é exatamente a razão de o resseguro poder ser escrito sobre ele.

### 🎱 Risk — Modelo Coletivo

Perda agregada de `S = X₁ + … + X_N`, `LayeredSeverity` como decorator, e a **recursão de Panjer**, que produz a distribuição exata da perda agregada sem números aleatórios.

### 🎲 Simulation — Monte Carlo

Fluxos xoshiro256** por tentativa — cada tentativa sorteia de seu próprio gerador, derivado da seed da execução e do índice da tentativa e de mais nada, então a tentativa 4.271 sorteia os mesmos números tenha rodado primeiro, por último, ou em outra máquina. Value at risk, tail value at risk, períodos de retorno e um erro padrão para cada um.

### 💰 Rating — Prêmios & Credibilidade

Um plano multiplicativo do tipo que um GLM Poisson ou gama com log link produz, com uma cotação que se explica passo a passo. O carregamento é uma **divisão**: `office = (risk premium + fixed expense) / (1 − commission − expense − profit)`. Também credibilidade de Bühlmann–Straub e de flutuação limitada — a variância negativa entre riscos é reportada, não truncada: significa que as diferenças observadas não são maiores que o acaso e a resposta honesta é credibilidade zero.

### 📋 Underwriting — Decisões

Regras declarativas que produzem aceitar, carregar, referir ou recusar, arbitradas por severidade. **Toda regra roda, sempre** — parar no primeiro decline esconde os outros motivos. Uma regra que não consegue ver os dados de que precisa retorna uma *referência*, não uma aceitação.

### 🔁 Reinsurance — Tratados

Quota share, surplus share, excesso de perda por risco e por ocorrência com reinstatement, e stop loss agregado — empilhados num programa e aplicados em ordem, cada tratado vendo o que o anterior deixou. Reinstatements são pro rata do valor, limitando a recuperação anual a `(n+1)` limites.

### 🗂️ Reserving — IBNR

Chain ladder, **erro padrão de Mack** (não é a raiz quadrada da soma dos quadrados — os anos de acidente compartilham seus fatores de desenvolvimento estimados, e os termos cruzados adicionam cerca de quinze por cento no triângulo padrão), Bornhuetter–Ferguson, Cape Cod e fatores de cauda.

---

</details>

## 📋 Regras de Negócio

<details>
<summary>▶️ <strong>Clique para expandir / recolher esta seção</strong></summary>

| # | Regra | Detalhe |
|---|-------|---------|
| **BR-01** | O carregamento é uma divisão | `(risk premium + fixed expense) / (1 − commission − expense − profit)`. Multiplicar por `1 + 0,32` em vez de dividir por `1 − 0,32` subcobra ~11% do prêmio office |
| **BR-02** | Média infinita é reportada, não lançada | Pareto com `α ≤ 1` não tem média finita — mas uma camada sobre ele ainda é precificada em forma fechada |
| **BR-03** | A ordem dos tratados é parte do contrato | Quota share primeiro, depois as camadas sobre a retenção; inverter produz recuperações erradas nos dois tratados e um total que ainda parece plausível |
| **BR-04** | Reinstatements modelados corretamente | Pro rata do valor, recuperação anual limitada a `(n+1)` limites — camada sem eles superestima a proteção exatamente nos anos para os quais foi comprada |
| **BR-05** | Toda regra de subscrição roda, sempre | Coletar todos os achados é a diferença entre um motor de regras e uma cadeia de `if` |
| **BR-06** | Dado faltante ⇒ referência, não aceitação | Uma regra que não vê seus dados não aprovou o risco — ela falhou em considerá-lo |
| **BR-07** | Credibilidade negativa é reportada, não truncada | Significa que as diferenças observadas não são maiores que o acaso; a credibilidade honesta é zero |
| **BR-08** | O total de Mack não é por quadratura | Anos de acidente compartilham fatores de desenvolvimento; somá-los em quadratura subestima a incerteza total |
| **BR-09** | A malha (lattice) recusa quando não pode ser honesta | Se o quantil da severidade não dimensiona a malha, diz o que fazer em vez de retornar uma cauda errada |

---

</details>

## ✨ Requisitos Funcionais

<details>
<summary>▶️ <strong>Clique para expandir / recolher esta seção</strong></summary>

| ID | Requisito | Prioridade | Status |
|----|-----------|------------|--------|
| **RF-01** | Seis leis de severidade & três de frequência com momentos, CDF, quantil, amostrador e LEV em forma fechada | 🔴 Alta | ✅ Implementado |
| **RF-02** | Recursão de Panjer para a distribuição exata da perda agregada | 🔴 Alta | ✅ Implementado |
| **RF-03** | Motor Monte Carlo com fluxos reproduzíveis por tentativa | 🔴 Alta | ✅ Implementado |
| **RF-04** | VaR, TVaR, períodos de retorno com erros padrão | 🔴 Alta | ✅ Implementado |
| **RF-05** | Plano de rateio multiplicativo que se explica sozinho | 🔴 Alta | ✅ Implementado |
| **RF-06** | Carregamento por divisão e dois métodos de credibilidade | 🔴 Alta | ✅ Implementado |
| **RF-07** | Subscrição declarativa: aceitar / carregar / referir / recusar | 🔴 Alta | ✅ Implementado |
| **RF-08** | Cinco tipos de tratado empilhados em ordem, com reinstatements | 🟡 Média | ✅ Implementado |
| **RF-09** | Chain ladder, Mack, Bornhuetter–Ferguson, Cape Cod, fatores de cauda | 🟡 Média | ✅ Implementado |
| **RF-10** | Comandos CLI: `rate`, `underwrite`, `simulate`, `reinsure`, `reserve`, `demo` | 🟡 Média | ✅ Implementado |
| **RF-11** | Toda quantidade conferida contra um método independente | 🔴 Alta | ✅ Implementado |

---

</details>

## ⚙️ Requisitos Não Funcionais

<details>
<summary>▶️ <strong>Clique para expandir / recolher esta seção</strong></summary>

| ID | Categoria | Requisito | Meta |
|----|-----------|-----------|------|
| **RNF-01** | 🔁 Determinismo | Execuções paralelas e seriais concordam | Até o último dígito (assegurado por teste) |
| **RNF-02** | 🔍 Auditabilidade | Todo prêmio derivável passo a passo | Cotação pronta para regulador e corretor |
| **RNF-03** | 🚫 Dependências | Dependências de runtime fora do motor | Zero |
| **RNF-04** | ⚖️ Correção | Tudo conferido contra método independente | Panjer, integração numérica, valores publicados |
| **RNF-05** | ⚡ Performance | A recursão de Panjer continua viável | Malha dimensionada pelo quantil próprio da severidade |
| **RNF-06** | 🧱 Honestidade sob falha | Recusar com instruções, nunca inventar número | Malha, decisões por referência, credibilidade negativa |

---

</details>

## 🗄️ Modelo de Dados

<details>
<summary>▶️ <strong>Clique para expandir / recolher esta seção</strong></summary>

> [!NOTE]
> Cedent é um motor de computação em memória: sem camada de persistência. Seu "modelo de dados" é a família de tipos matemáticos e de carteira.

### Tipos Centrais

```mermaid
erDiagram
    DISTRIBUTION ||--o{ SEVERITY : "seis leis"
    DISTRIBUTION ||--o{ FREQUENCY : "três leis"
    SEVERITY }o--o{ LEV : "forma fechada E[min(X,d)]"
    LEV }o--o{ LAYER : "franquia / limite / franquia pura"
    FREQUENCY ||--o{ COLLECTIVE : "agregado S = X1+...+XN"
    SEVERITY ||--o{ COLLECTIVE : ""
    COLLECTIVE ||--o{ PANJER : "distribuição exata"
    COLLECTIVE ||--o{ SIMULATION : "fluxos por tentativa"
    TREATY }o--o{ PROGRAMME : "empilhados em ordem"
    RESERVING ||--o{ TRIANGLE : "chain ladder / Mack / BF / Cape Cod"
```

| Tipo | Papel |
|------|-------|
| `ISeverityDistribution` não é o padrão | `LayerExpectedValue` etc. são métodos de extensão |
| `LayeredSeverity` | Transformação franquia-e-limite como decorator |
| `CollectiveRiskModel` | Frequência + severidade → distribuição da perda agregada |
| `RatingPlan` | Fatores multiplicativos, derivação da cotação |
| `UnderwritingRule` | Decisão declarativa, arbitrada por severidade |
| `Treaty` / `Programme` | Contratos de resseguro empilhados, aplicados em ordem |
| `Triangle` | Dados de desenvolvimento pagos/incorridos para reservas |

---

</details>

## 🔄 Fluxos do Sistema

<details>
<summary>▶️ <strong>Clique para expandir / recolher esta seção</strong></summary>

### Fluxo de Simulação

```mermaid
flowchart TD
    A([seed + índice da tentativa]) --> B[fluxo xoshiro256** por tentativa]
    B --> C[sortear contagem de sinistros N]
    C --> D[sortear severidades X1..Xn]
    D --> E[somar no ano agregado S]
    E --> F{todos os meio milhão de trials?}
    F -->|não| B
    F -->|sim| G[distribuição empírica de perda]
    G --> H[VaR / TVaR / períodos de retorno / erros padrão]
    H --> I[comparar com Panjer exato]
```

### Fluxo do Programa de Resseguro

```mermaid
flowchart TD
    A([perda original]) --> B[quota share cede sua parte]
    B --> C[camadas XoL anexam-se à retenção]
    C --> D[stop loss agregado sobre o restante]
    D --> E[perda líquida retida]
    E --> F{segunda ordem de empilhamento}
    F -->|mesma perda| G[recuperações diferem — a ordem é contratual]
```

### Fluxo de Decisão de Subscrição

```mermaid
flowchart TD
    A([envio do risco]) --> B[rodar TODAS as regras]
    B --> C{dado faltante?}
    C -->|sim| D[REFERIR — não aprovado]
    C -->|não| E[coletar todos os achados]
    E --> F[arbitrar por severidade: aceitar / carregar / referir / recusar]
```

---

</details>

## 🔐 Segurança

<details>
<summary>▶️ <strong>Clique para expandir / recolher esta seção</strong></summary>

### Controles Implementados

| Control | Implementação | Efeito |
|---------|---------------|--------|
| 🧮 **Integridade numérica** | Todo output conferido contra método independente | Um número errado porém plausível é pego, não entregue |
| 🔢 **Procedência da aleatoriedade** | Seed + índice da tentativa → fluxo determinístico | Resultados reproduzíveis entre máquinas e contagens de threads |
| 📉 **Falhas honestas** | Recusa da malha, credibilidade negativa, referências | Sem precisão inventada em caudas ou decisões |
| 🚫 **Zero superfície de ataque** | Sem I/O de rede, sem banco, sem chamadas externas | Nada a atacar além de um CLI sobre stdin/stdout |

### Limitações de Segurança Conhecidas

| Limitação | Risco | Caminho de mitigação |
|-----------|-------|----------------------|
| 🖥️ **Só CLI de console** | Resultados são computados localmente por quem executa | Empacotar como serviço/camada de relatórios para cargas compartilhadas |
| 📄 **Sem camada de validação de dados** | Inputs de triângulo malformados podem produzir reservas enganosas | Adicionar validação de schema nos inputs de carteira/triângulo |

---

</details>

## 🚀 Instalação & Execução

<details>
<summary>▶️ <strong>Clique para expandir / recolher esta seção</strong></summary>

### Pré-requisitos

```bash
dotnet --version    # SDK .NET 10
```

### Rodar os testes

```bash
dotnet test                                   # 127 testes
```

### Rodar a demo

```bash
dotnet run --project src/Cedent.Cli -c Release -- demo
```

### Comandos CLI

| Comando | O que faz |
|---------|-----------|
| `rate` | Build-up de prêmio numa carteira |
| `underwrite` | Decisão sobre um envio |
| `simulate` | Distribuição de perda Monte Carlo vs. Panjer exato |
| `reinsure` | Recuperações do programa e posições líquidas |
| `reserve` | Chain ladder / Mack / BF / Cape Cod num triângulo |
| `demo` | Exemplo trabalhado de tudo em um livro |

---

</details>

## 🧪 Testes Automatizados

<details>
<summary>▶️ <strong>Clique para expandir / recolher esta seção</strong></summary>

> [!IMPORTANT]
> Tudo é conferido contra algo que não é ele mesmo. Um motor de perda Monte Carlo é muito fácil de escrever de um jeito sutilmente errado — então a maior parte do trabalho aqui foi arranjar para que sempre exista um árbitro independente.

| O quê | Conferido Contra |
| --- | --- |
| A simulação | Recursão de Panjer — exata, determinística, sem números aleatórios |
| Todo valor esperado limitado | Integração numérica da própria função de sobrevivência da distribuição |
| Momentos compostos | `Var[S] = E[N]Var[X] + Var[N]E[X]²`; para Poisson composta, `λE[X²]` |
| Erro padrão de Mack | Os 2.447.095 publicados para o triângulo de Taylor–Ashe |
| O chain ladder | Os 18.680.856 publicados para o mesmo |
| Excesso de perda por risco | `E[N] × E[camada]`, ambos em forma fechada |
| As funções especiais | Valores publicados para `erf`, `Φ`, `Φ⁻¹`, `Γ`, a beta incompleta |

### Três Bugs Que Valem Ser Escritos

| # | O que deu errado | A correção |
|---|------------------|------------|
| 🐛 1 | A heurística de malha do Panjer subestimava o alcance de caudas pesadas; a correção "crescer até capturar" era quadrática e nunca terminava | Dimensionar a malha uma vez pelo quantil próprio da severidade; recusar imediatamente quando não computável, dizendo o que fazer |
| 🐛 2 | O erro padrão reportado no 99,5º percentil era maior que o percentil — uma janela fixa de meio por cento alcançava além da última observação | Usar uma estimativa de densidade adequada na diferença finita |
| 🐛 3 | Membros padrão de interface forçavam converter um `Pareto` para pedir custo de camada | `LayerExpectedValue` e amigos agora são métodos de extensão |

`dotnet test` roda **127 testes**; várias falhas durante o build eram premissas erradas nos próprios testes do autor, não no código.

---

</details>

## 📊 Métricas & Monitoramento

<details>
<summary>▶️ <strong>Clique para expandir / recolher esta seção</strong></summary>

| Métrica | Valor |
|---------|-------|
| Arquivos fonte (motor e testes) | 28 |
| Linhas incluindo testes | ~7.950 |
| Testes | 127 |
| Leis de severidade (LEV em forma fechada) | 6 |
| Leis de frequência | 3 |
| Tipos de tratado | 5 + stop loss agregado |
| Dependências de runtime | 0 |
| Framework alvo | .NET 10 |
| RNG | xoshiro256** → SplitMix64 |
| Escala da simulação | 500.000 anos simulados |

### Comandos de Diagnóstico

```bash
dotnet test
dotnet run --project src/Cedent.Cli -c Release -- demo
```

---

</details>

## ⚠️ Limitações Conhecidas

<details>
<summary>▶️ <strong>Clique para expandir / recolher esta seção</strong></summary>

| Categoria | Problema | Status |
|-----------|----------|--------|
| 🖥️ **Só console** | Sem API HTTP, camada de serviço ou front de relatórios | ⚠️ Fora de escopo — é um motor de computação |
| 🗄️ **Modelo em memória** | Carteiras e triângulos são construídos em código, não carregados de arquivos | ⚠️ Trabalho futuro — importadores/exportadores |
| 🌀 **Malha de cauda pesada** | Panjer em caudas Pareto extremas ainda pode exceder malhas viáveis | ⚠️ Recusa-se honestamente com instruções |
| 📊 **Escala de uma máquina** | A simulação de meio milhão de tentativas roda em um processo | ⚠️ Trabalho futuro — tentativas distribuídas (fluxos já são reproduzíveis por tentativa) |

</details>

---

<div align="center">

---

### 📊 Cedent

*Um motor atuarial, construído a partir das distribuições.*

[![C#](https://img.shields.io/badge/Powered%20by-C%23%20%2F%20.NET%2010-68217A?style=flat-square&logo=csharp&logoColor=white)]()
[![xUnit](https://img.shields.io/badge/Testado%20com-xUnit%20127%20testes-C64322?style=flat-square&logo=xunit&logoColor=white)]()
[![Zero Deps](https://img.shields.io/badge/Zero%20Dependências%20de%20Runtime-10B981?style=flat-square)]()

<br/>

```
"Todo número é conferido contra algo que não é ele mesmo."
```

</div>