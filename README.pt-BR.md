# CadenceStudy

[English](README.md) | **Português (BR)**

![.NET 10](https://img.shields.io/badge/.NET-10.0-512BD4?logo=dotnet&logoColor=white)
![Angular](https://img.shields.io/badge/Angular-Signals-DD0031?logo=angular&logoColor=white)
![SQLite](https://img.shields.io/badge/SQLite-EF%20Core-003B57?logo=sqlite&logoColor=white)
![Scalar](https://img.shields.io/badge/OpenAPI-Scalar-1C1C1C)
![Workflow](https://img.shields.io/badge/Workflow-Spec--Driven%20Development-0969DA)
![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)

Planejador de estudos com repetição espaçada e acesso por convite, construído com **.NET 10 (Vertical Slice Architecture)**, **Angular (Signals)**, **SQLite**, **Scalar** e **Spec-Driven Development (SDD)**.

> **Status:** As especificações aprovadas em [`/specs`](specs/) definem a arquitetura alvo abaixo (login Google OIDC por convite, IA gerenciada no servidor, plano editável por pré-requisitos, aulas sob demanda, BKT + SM-2 e painel administrativo). A implementação está sendo entregue em fatias via Pull Requests para `main`.

---

## Arquitetura Alvo (Specs Aprovadas)

```mermaid
flowchart LR
    SPA["Angular SPA<br/>(Signals + XSRF Same-Origin)"]
    API["ASP.NET Core Minimal APIs<br/>(Vertical Slices + Auth/CSRF/Limites)"]
    DOMAIN["Pure Domain<br/>(BKT, SM-2, Mastery, DAG, TodayQueue)"]
    INFRA["Infrastructure<br/>(EF Core SQLite WAL & IA Server-Only)"]
    SQLITE[("SQLite Database")]
    AI["Provedor de IA no Servidor<br/>(AiProviderOptions via Secret Manager / Env)"]

    SPA --> API
    API --> DOMAIN
    API --> INFRA
    INFRA --> SQLITE
    INFRA --> AI
```

---

## Principais Decisões do MVP

- **Fluxo de estudo:**
  1. O aluno informa tema (`Subject`), objetivo (`Goal`) e tempo diário (`DailyMinutes`).
  2. A IA gera um plano editável e ordenado por pré-requisitos (no idioma da entrada do aluno).
  3. Aulas sob demanda (`Explanation`, `Example`, `CommonMistakes`, `Summary`) são validadas, sanitizadas e salvas (com opção explícita de regeneração).
  4. Quizzes baseados na aula são gerados e corrigidos no servidor, com botões **"I don't know"** ("não sei") e **"Question has an error"** ("questão com erro").
  5. A tela **Today** exibe revisões pendentes primeiro (incluindo manutenção de conceitos dominados) e depois conteúdo novo desbloqueado.
  6. Ao errar ou clicar em "não sei", o aluno vê o trecho relacionado à aula salva.

- **Motor de aprendizagem (`Domain/` puro):**
  - **BKT (Bayesian Knowledge Tracing)** por conceito com valores iniciais configuráveis: domínio `0,50`, chute `0,25`, deslize `0,10`, aprendizado `0,10`.
  - **SM-2 clássico** derivado do domínio (`>=0,95 -> 5`, `>=0,80 -> 4`, `>=0,60 -> 3`, `>=0,40 -> 2`, `>=0,20 -> 1`, `<0,20 -> 0`), sem *deadline clamping*.
  - **"Dominado":** domínio `>= 0,95` e acertos não contestados em **2 dias UTC diferentes** com **2 perguntas diferentes**.
  - Questão contestada nunca altera domínio, agendamento ou evidências de domínio.

- **Segurança e governança:**
  - **Chave de IA apenas no servidor** (`AiProviderOptions`): `dotnet user-secrets` em desenvolvimento e Secret Manager / variável de ambiente em produção. Overrides do cliente via header, corpo ou query são rejeitados (`400`).
  - **Login somente com Google (OIDC/PKCE)** identificado por `iss` + `sub` com e-mail verificado, beta por convite, cookie `HttpOnly`/`Secure`/`SameSite=Lax`, revogação via `SessionVersion` e exclusão da própria conta/dados.
  - **Painel administrativo** (primeiro admin por configuração `Auth:InitialAdminEmail`): usuários, convites, consumo e custo estimado, limites, bloqueio imediato, pausa global de IA e log de auditoria — sem exibir chave de IA nem conteúdo de estudo dos usuários.
  - **Limites atômicos:** por IP, por usuário, concorrência e teto global diário de gasto (`429` com `Retry-After` / `retryAt`; `503` quando pausado).
  - **Hardening web:** proteção CSRF, CSP estrita, HTTPS/HSTS, isolamento por usuário, limite de payload de `64 KB` e proibição de logar segredos ou tokens.

---

## Especificações (`/specs`)

- [`specs/00-architecture-and-conventions.md`](specs/00-architecture-and-conventions.md) — Política de idioma, stack, itens fora de escopo, IA no servidor, segurança e guardrails SDD.
- [`specs/01-domain-rules.md`](specs/01-domain-rules.md) — Entidades, BKT, mapeamento SM-2, critério "Dominado", fila Today e limites atômicos.
- [`specs/02-mvp-slices.md`](specs/02-mvp-slices.md) — Políticas de API, 24 vertical slices backend, telas Angular, limpeza do legado e critérios de aceite.

---

## Desenvolvimento Local

### Pré-requisitos
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- [Node.js 22+](https://nodejs.org/) e `npm`

### Configuração
Consulte as variáveis documentadas em [`.env.example`](.env.example). Em desenvolvimento .NET local, use **User Secrets** (nunca versione segredos):

```bash
cd backend/src/CadenceStudy.Api
dotnet user-secrets init
dotnet user-secrets set "AiProvider:ApiKey" "<sua-chave>"
dotnet user-secrets set "Auth:Google:ClientId" "<seu-client-id>"
dotnet user-secrets set "Auth:Google:ClientSecret" "<seu-client-secret>"
dotnet user-secrets set "Auth:InitialAdminEmail" "<seu-email>"
```

### Rodar Backend e Frontend
```bash
# Backend (.NET 10)
cd backend/src/CadenceStudy.Api
dotnet run

# Frontend (Angular)
cd frontend/cadence-study-web
npm ci
npm start
```

### Testes e Auditoria de Dependências
```bash
# Backend
cd backend
dotnet test
dotnet list package --vulnerable --include-transitive

# Frontend
cd frontend/cadence-study-web
npm test -- --watch=false
npm audit --omit=dev --audit-level=high
```

---

## Segurança e Licença

- Para reportar vulnerabilidades de forma privada, consulte [`SECURITY.md`](SECURITY.md).
- Licenciado sob a **Licença MIT** — consulte [`LICENSE`](LICENSE).
