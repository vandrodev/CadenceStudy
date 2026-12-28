# CadenceStudy

[English](README.md) | **Português (BR)**

![.NET 10](https://img.shields.io/badge/.NET-10.0-512BD4?logo=dotnet&logoColor=white)
![Angular](https://img.shields.io/badge/Angular-Signals-DD0031?logo=angular&logoColor=white)
![SQLite](https://img.shields.io/badge/SQLite-EF%20Core-003B57?logo=sqlite&logoColor=white)
![Scalar](https://img.shields.io/badge/OpenAPI-Scalar-1C1C1C)
![Tests](https://img.shields.io/badge/Tests-48%20passing-2EA44F)
![Workflow](https://img.shields.io/badge/Workflow-Spec--Driven%20Development-0969DA)
![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)

Planejador de estudos full-stack baseado em **repetição espaçada determinística**, construído com **.NET 10 (Vertical Slice Architecture)**, **Angular (Signals)**, **SQLite**, **Scalar** e **Spec-Driven Development (SDD)**.

> **Sem CRUD genérico.** O CadenceStudy combina o algoritmo clássico **SM-2**, **Deadline Clamping** (ajuste automático de intervalos ao prazo da prova), **Daily Review Cap** (limite diário sem efeitos colaterais) e integração opcional de IA no modelo **BYOK (Bring Your Own Key)**.

---

## Sumário

- [Qual problema ele resolve](#qual-problema-ele-resolve)
- [Prints do momento atual](#prints-do-momento-atual)
- [Arquitetura utilizada](#arquitetura-utilizada)
- [Por que essa arquitetura foi escolhida (ADRs)](#por-que-essa-arquitetura-foi-escolhida-adrs)
- [Regras de domínio principais](#regras-de-domínio-principais)
- [Endpoints da API](#endpoints-da-api)
- [Como rodar o projeto localmente](#como-rodar-o-projeto-localmente)
- [Como contribuir](#como-contribuir)
- [Licença](#licença)

---

## Qual problema ele resolve

Quem estuda para provas, certificações ou entrevistas técnicas geralmente enfrenta quatro problemas reais:

1. **Esquecimento rápido (Curva do Esquecimento):** revisar tudo de uma vez na véspera não gera retenção duradoura. O CadenceStudy usa o algoritmo **SM-2** (escala `0–5`) para agendar revisões no intervalo ideal de cada tópico.
2. **Revisões agendadas depois da prova:** em apps tradicionais de repetição espaçada, se você domina um tema, o algoritmo pode agendar a próxima revisão para *depois* da data do exame. O **Deadline Clamping** impede que `NextReviewDate` ultrapasse o `TargetDeadline` enquanto você ainda está em preparação — entrando automaticamente em *Maintenance Mode* após o prazo.
3. **Efeito bola de neve (burnout por backlog):** acumular 30 revisões atrasadas faz o estudante abandonar o plano. O **Daily Review Cap** limita a fila diária ao teto configurado (ex.: `5` ou `10` tópicos/dia), prioriza deterministicamente os itens mais difíceis e atrasados, e mostra de forma transparente quantos tópicos foram adiados (`DeferredCount`) sem alterar o estado do banco.
4. **Fricção para testar e integrar IA:** muitos projetos exigem chaves pagas ou variáveis de ambiente no servidor para sequer subir. O CadenceStudy funciona imediatamente em **Demo / Mock Mode** (`MockAiStudyProvider`) sem configuração nenhuma e permite que cada usuário conecte sua própria chave (**NVIDIA NIM**, **Groq** ou **OpenAI**) via cabeçalhos HTTP (`X-Ai-*`), sem persistir segredos no backend.

---

## Prints do momento atual

### Dashboard — Planos de Estudo
Visão geral com planos ativos, prazo final (`TargetDeadline`), total de tópicos, limite diário e contador de revisões pendentes para hoje.

![Dashboard do CadenceStudy](docs/screenshots/01-dashboard.png)

### Criação de Plano de Estudo (`/plans/new`)
Formulário para gerar uma trilha estruturada por assunto com IA (ou em modo demo) ou informar tópicos manualmente, definindo data limite, limite diário de revisões e quantidade máxima de tópicos.

![Tela de Criação de Plano de Estudo](docs/screenshots/02-create-plan.png)

### Sessão de Revisão (`/plans/:planId/review`)
Exibe o aviso transparente de **Daily Cap** (tópicos adiados para manter o foco), barra de progresso, métricas SM-2 atuais (`Ease`, `Interval`, `Reps`), resumo do tópico e a escala de autoavaliação `0–5`.

![Sessão de Revisão com Daily Cap e Escala SM-2](docs/screenshots/03-review-session.png)

### Quiz Prático Gerado na Revisão
Geração sob demanda de perguntas de múltipla escolha para testar a retenção ativa antes de avaliar o nível de domínio no SM-2.

![Quiz Prático Gerado na Sessão de Revisão](docs/screenshots/04-quiz-session.png)

### Configurações de IA (BYOK Opcional)
Modal acessível pela barra superior que permite informar `API Key`, `Base URL` e `Model` compatíveis com OpenAI. Sem chave configurada, a aplicação permanece em **Demo / Mock Mode**.

![Modal de Configurações de IA BYOK](docs/screenshots/05-ai-settings.png)

### Documentação Interativa da API (Scalar OpenAPI)
Disponível automaticamente em ambiente de desenvolvimento em `http://localhost:5043/scalar/v1`.

![Documentação OpenAPI com Scalar](docs/screenshots/06-scalar-api.png)

---

## Arquitetura utilizada

O projeto adota um monorepo com separação clara entre **backend (.NET 10)**, **frontend (Angular com Signals)** e **especificações versionadas (`/specs`)**.

### Visão Geral do Sistema

```mermaid
flowchart LR
    SPA["Angular SPA<br/>(Signals + BYOK Interceptor)"]
    API["ASP.NET Core Minimal APIs<br/>(5 Vertical Slices)"]
    DOMAIN["Pure Domain<br/>(Sm2Scheduler, DailyQueueSelector)"]
    INFRA["Infrastructure<br/>(EF Core SQLite & RoutingAiStudyProvider)"]
    SQLITE[("SQLite Database")]
    ROUTER["RoutingAiStudyProvider"]
    OPENAI["OpenAiCompatibleStudyProvider<br/>(NVIDIA NIM / Groq / OpenAI)"]
    MOCK["MockAiStudyProvider<br/>(Demo Mode fallback)"]

    SPA --> API
    API --> DOMAIN
    API --> INFRA
    INFRA --> SQLITE
    INFRA --> ROUTER
    ROUTER -- "X-Ai-Api-Key presente" --> OPENAI
    ROUTER -- "Sem API key" --> MOCK
```

### Fluxo de Revisão e Agendamento (SM-2)

```mermaid
sequenceDiagram
    actor Estudante
    participant UI as ReviewSessionComponent
    participant API as POST /api/study-topics/{id}/reviews
    participant Handler as SubmitReviewHandler
    participant Scheduler as Sm2Scheduler
    participant DB as AppDbContext.SaveChangesAsync()

    Estudante->>UI: Avalia retenção (0–5)
    UI->>API: HTTP POST { qualityScore }
    API->>Handler: Handle(topicId, request)
    Handler->>Scheduler: Calculate(topic, qualityScore, today, targetDeadline)
    Note over Scheduler: SM-2 Clássico + Deadline Clamping<br/>(Maintenance Mode se today >= TargetDeadline)
    Scheduler-->>Handler: Novo agendamento + flag de clamping
    Handler->>DB: Transação atômica:<br/>atualiza StudyTopic + registra ReviewLog imutável
    DB-->>Handler: Commit concluído
    Handler-->>API: Payload da revisão
    API-->>UI: 200 OK (intervalo, EF, próxima data)
```

### Estrutura de Pastas

```text
CadenceStudy/
├── specs/                                  # Especificações SDD (arquitetura, regras e slices)
│   ├── 00-architecture-and-conventions.md
│   ├── 01-domain-rules.md
│   └── 02-mvp-slices.md
├── backend/
│   ├── src/CadenceStudy.Api/
│   │   ├── Domain/                         # Entidades, contratos de provedor e regras puras
│   │   │   ├── Entities/
│   │   │   ├── Providers/
│   │   │   └── Scheduling/                 # Sm2Scheduler & DailyQueueSelector
│   │   ├── Features/                       # Vertical Slices por caso de uso
│   │   │   ├── StudyPlans/
│   │   │   │   ├── CreateStudyPlan/
│   │   │   │   └── ListStudyPlans/
│   │   │   └── Reviews/
│   │   │       ├── GetDailyQueue/
│   │   │       ├── GenerateTopicQuiz/
│   │   │       └── SubmitReview/
│   │   ├── Infrastructure/
│   │   │   ├── Ai/                         # Routing, OpenAI-compatible & Mock providers
│   │   │   └── Persistence/                # AppDbContext + Fluent API configurations
│   │   └── Program.cs
│   └── tests/CadenceStudy.Tests/           # 39 testes unitários e de handlers (xUnit)
└── frontend/cadence-study-web/
    └── src/app/
        ├── core/                           # Configuração de IA, interceptor BYOK e ProblemDetails
        ├── features/                       # Dashboard, Create Plan e Review Session
        └── shared/                         # AI Settings Modal
```

---

## Por que essa arquitetura foi escolhida (ADRs)

| ADR | Decisão | Por quê / Trade-off |
| :--- | :--- | :--- |
| **ADR-01** | **Vertical Slice Architecture** (sem MediatR e sem AutoMapper) | Mantém `Endpoint`, `Handler`, `Validator` e `Contracts` de cada caso de uso no mesmo diretório. A injeção direta e o mapeamento explícito eliminam indireções, reflexão e "mágica" na hora de depurar. |
| **ADR-02** | **Camada `Domain/` pura e isolada do EF Core** | As regras de negócio não dependem de ORM, HTTP ou banco de dados. A configuração do EF Core fica isolada em `Infrastructure/Persistence/Configurations/` via Fluent API, mantendo as entidades limpas e testáveis. |
| **ADR-03** | **Abstração nativa `TimeProvider`** | Substitui chamadas diretas a `DateTime.UtcNow` ou `DateOnly.FromDateTime(DateTime.Now)`. Isso garante testes rápidos e determinísticos para SM-2, Deadline Clamping e fila diária. |
| **ADR-04** | **BYOK (`X-Ai-*` headers) + `HttpClient` nativo + `MockAiStudyProvider`** | Zero SDKs de IA de terceiros. Permite rodar em **Demo Mode** imediatamente sem chaves, ao mesmo tempo em que suporta qualquer provedor compatível com OpenAI (NVIDIA NIM, Groq, OpenAI) sem armazenar segredos no servidor. |
| **ADR-05** | **Spec-Driven Development (`/specs`)** | As especificações versionadas servem como fonte única da verdade antes da implementação, mantendo decisões, invariantes e entregas consistentes e fáceis de revisar. |
| **ADR-06** | **Stack oficial Microsoft/Angular + SCSS puro** | Sem bibliotecas pesadas de componentes de UI. Reduz tamanho do bundle, atrito de atualização e lock-in visual, destacando recursos modernos do Angular (Standalone Components, Signals e control flow `@if`/`@for`). |

---

## Regras de domínio principais

Toda a lógica de agendamento vive em classes C# puras em `backend/src/CadenceStudy.Api/Domain/Scheduling/`:

- **SM-2 Clássico (escala `0–5`):**
  - Fator de facilidade: `EF' = EF + (0.1 - (5 - q) * (0.08 + (5 - q) * 0.02))`.
  - Piso mínimo de **`1.3`**, arredondado para 2 casas decimais com `MidpointRounding.AwayFromZero`.
  - Se **`q < 3`**: reseta `Repetitions = 0` e `IntervalDays = 1`.
  - Se **`q >= 3`**: `Repetitions == 0 → 1 dia`, `Repetitions == 1 → 6 dias`, `Repetitions >= 2 → round(PreviousIntervalDays * EF', AwayFromZero)`, incrementando `Repetitions`.
- **Deadline Clamping:**
  - Enquanto `today < TargetDeadline`, se `today.AddDays(IntervalDays) > TargetDeadline`, limita `NextReviewDate = TargetDeadline` e marca `WasClampedToDeadline = true`.
  - Quando `today >= TargetDeadline`, entra automaticamente em **Maintenance Mode** (sem clamping).
- **Daily Review Cap:**
  - Consulta `GET` **sem efeitos colaterais** (`GET /api/study-plans/{planId}/daily-queue`).
  - Filtra tópicos com `NextReviewDate <= today`, ordena deterministicamente por **`EaseFactor ASC` → `NextReviewDate ASC` → `OrderIndex ASC`** e aplica o limite `DailyReviewCap`.
  - Retorna **`TotalDueCount`** e **`DeferredCount`** (`max(0, TotalDueCount - DailyReviewCap)`).

---

## Endpoints da API

| Método | Rota | Vertical Slice | Descrição |
| :--- | :--- | :--- | :--- |
| `POST` | `/api/study-plans` | `CreateStudyPlan` | Cria um plano com tópicos gerados por IA (ou mock) ou manuais. |
| `GET` | `/api/study-plans` | `ListStudyPlans` | Lista os planos existentes com métricas e pendências do dia. |
| `GET` | `/api/study-plans/{planId}/daily-queue` | `GetDailyQueue` | Retorna a fila diária priorizada respeitando o `DailyReviewCap`. |
| `POST` | `/api/study-topics/{topicId}/quiz` | `GenerateTopicQuiz` | Gera perguntas de múltipla escolha para o tópico selecionado. |
| `POST` | `/api/study-topics/{topicId}/reviews` | `SubmitReview` | Processa a nota `0–5` (SM-2 + clamping) e grava um `ReviewLog` imutável. |

---

## Como rodar o projeto localmente

### Pré-requisitos

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- [Node.js 22+](https://nodejs.org/) e `npm`

### 1. Clonar o repositório

```bash
git clone https://github.com/vandrodev/CadenceStudy.git
cd CadenceStudy
```

### 2. Rodar o Backend (.NET 10 + SQLite + Scalar)

```bash
cd backend/src/CadenceStudy.Api
dotnet run
```

- O banco SQLite (`cadencestudy.db`) é criado automaticamente na inicialização via `EnsureCreated()`.
- **API:** `http://localhost:5043`
- **Documentação Scalar (OpenAPI):** `http://localhost:5043/scalar/v1`

### 3. Rodar o Frontend (Angular)

Em outro terminal:

```bash
cd frontend/cadence-study-web
npm install
npm start
```

- **Aplicação Web:** `http://localhost:4200`

### 4. Executar os testes

- **Backend (xUnit — 39 testes passando):**
  ```bash
  cd backend
  dotnet test
  ```

- **Frontend (Vitest — 9 testes passando):**
  ```bash
  cd frontend/cadence-study-web
  npm test -- --watch=false
  ```

> **Dica BYOK:** O projeto já funciona prontinho em **Demo / Mock Mode** sem nenhuma API Key. Se quiser usar geração real de tópicos e quizzes, clique em **AI Settings** na barra superior e informe uma chave da **NVIDIA NIM**, **Groq** ou **OpenAI** — ela fica apenas no navegador e é enviada por requisição via header `X-Ai-Api-Key`.

---

## Como contribuir

Contribuições são muito bem-vindas! Para manter o projeto consistente:

1. Faça um **fork** do repositório e crie uma branch para sua mudança:
   ```bash
   git checkout -b feat/minha-melhoria
   ```
2. **Leia as specs em `/specs` antes de codificar** (Spec-Driven Development):
   - [`specs/00-architecture-and-conventions.md`](specs/00-architecture-and-conventions.md)
   - [`specs/01-domain-rules.md`](specs/01-domain-rules.md)
   - [`specs/02-mvp-slices.md`](specs/02-mvp-slices.md)
3. **Convenção de idioma no código:** conforme a spec de arquitetura, código, nomes de arquivos, rotas, comentários e mensagens de commit devem ser escritos em **inglês**.
4. **Mantenha o padrão do projeto:** sem MediatR, AutoMapper ou SDKs de IA de terceiros sem aprovação prévia nas specs; utilize `TimeProvider` em vez de `DateTime.Now`.
5. **Adicione/atualize testes** e garanta que backend e frontend passem localmente:
   ```bash
   cd backend && dotnet test
   cd ../frontend/cadence-study-web && npm test -- --watch=false
   ```
6. Abra um **Pull Request** usando commits semânticos (ex.: `feat(api): ...`, `fix(web): ...`, `docs: ...`) descrevendo claramente a motivação da alteração.

---

## Licença

Este projeto está licenciado sob a **Licença MIT** — consulte o arquivo [LICENSE](LICENSE) para mais detalhes.

---

Desenvolvido com ❤️ por Evandro Santos.
