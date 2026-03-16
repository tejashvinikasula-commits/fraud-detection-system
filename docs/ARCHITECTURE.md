# Fraud Detection & Account Closure Automation - Architecture

## End-to-End Sequence Flow

```mermaid
sequenceDiagram
    participant EH as Azure Event Hubs
    participant SB as Azure Service Bus
    participant IA as Ingestion Agent
    participant ADA as Anomaly Detection Agent
    participant RSA as Risk Scoring Agent
    participant DA as Decision Agent
    participant AEA as Action Execution Agent
    participant HITL as HITL Agent
    participant CA as Closure Agent
    participant OAI as Azure OpenAI (GPT-4o)
    participant AIS as Azure AI Search
    participant CDB as Cosmos DB
    participant SQL as Azure SQL
    participant ACS as Azure Comm Services
    participant BS as Blob Storage

    EH->>SB: Transaction event published
    SB->>IA: Trigger ingestion
    IA->>IA: Normalize & sanitize data
    IA->>SQL: Write audit entry
    IA->>ADA: Pass normalized transaction

    ADA->>CDB: Fetch account profile
    ADA->>ADA: ML-based fraud scoring
    ADA->>OAI: Contextual reasoning (edge cases)
    OAI-->>ADA: AI analysis result
    ADA->>SQL: Write audit entry
    ADA->>RSA: Pass anomaly score

    RSA->>CDB: Fetch behavioral signals
    RSA->>RSA: Calculate velocity, geo, device, login scores
    RSA->>RSA: Apply rules engine (R001-R005)
    RSA->>RSA: Hybrid scoring (60% ML + 40% Rules)
    RSA->>SQL: Write audit entry
    RSA->>DA: Pass composite risk score

    DA->>AIS: RAG - retrieve similar fraud cases
    AIS-->>DA: Past case precedents
    DA->>OAI: Chain-of-thought reasoning + function calling
    OAI-->>DA: Structured decision (Monitor/Flag/Suspend/Close)
    DA->>SQL: Write audit entry
    DA->>AEA: Pass decision result

    alt Decision = Flag
        AEA->>CDB: Create fraud case
        AEA->>ACS: Notify customer (email + SMS)
        AEA->>SQL: Write audit log
    else Decision = Suspend
        AEA->>CDB: Freeze account (status = Suspended)
        AEA->>CDB: Create fraud case
        AEA->>ACS: Notify customer
        AEA->>SQL: Write audit log
    else Decision = Close (requires review)
        AEA->>CDB: Freeze account
        AEA->>CDB: Create fraud case
        AEA->>HITL: Create review task
        HITL->>CDB: Store review task (status = Pending)
        HITL-->>HITL: Wait for analyst approval (Durable Functions)
        Note over HITL: 24-hour timeout
        HITL->>CA: On approval, proceed to closure
    end

    CA->>CDB: Set account status = Closed (idempotent)
    CA->>OAI: Generate fraud investigation summary
    CA->>CA: Build PDF fraud report
    CA->>BS: Archive report + case data
    CA->>SB: Publish AccountClosedEvent
    Note over SB: Event Grid -> Power BI
```

## Component Architecture

```mermaid
graph TB
    subgraph "API Layer"
        API[ASP.NET Core 8 Web API]
        FC[FraudDetectionController]
        AC[AccountController]
        RC[ReviewController]
        MW[Middleware<br/>Correlation ID + Exception Handling]
    end

    subgraph "CQRS Layer"
        MR[MediatR]
        CMD[Commands<br/>DetectFraud, Suspend, Close, SubmitReview]
        QRY[Queries<br/>GetRisk, GetAudit, GetPendingReviews]
    end

    subgraph "Agent Layer"
        IA[Ingestion Agent]
        ADA[Anomaly Detection Agent]
        RSA[Risk Scoring Agent]
        DA[Decision Agent]
        AEA[Action Execution Agent]
        HITL[HITL Agent]
        CA[Closure Agent]
    end

    subgraph "Orchestration Layer"
        DF[Azure Durable Functions]
        ORCH[FraudWorkflowOrchestrator]
        ACT[Activity Functions]
    end

    subgraph "Infrastructure Layer"
        OAI[Azure OpenAI Service]
        AIS[Azure AI Search]
        CDB[(Cosmos DB)]
        SQL[(Azure SQL)]
        SB[Service Bus]
        BS[Blob Storage]
        ACS[Communication Services]
        KV[Key Vault]
        AI[Application Insights]
    end

    API --> MR
    MR --> CMD
    MR --> QRY
    CMD --> IA
    CMD --> ADA
    CMD --> RSA
    CMD --> DA
    CMD --> AEA

    SB --> ORCH
    ORCH --> ACT
    ACT --> IA
    ACT --> ADA
    ACT --> RSA
    ACT --> DA
    ACT --> AEA
    ACT --> HITL
    ACT --> CA

    DA --> OAI
    DA --> AIS
    ADA --> OAI
    CA --> OAI

    IA --> CDB
    ADA --> CDB
    RSA --> CDB
    AEA --> CDB
    HITL --> CDB
    CA --> CDB

    AEA --> SQL
    CA --> BS
    CA --> SB
    AEA --> ACS
```

## Agent Responsibilities

| Agent | Role | Input | Output | Azure Services |
|-------|------|-------|--------|----------------|
| **Ingestion** | Normalize transaction data | Raw Transaction | NormalizedTransaction | Event Hubs, Service Bus |
| **Anomaly Detection** | Score fraud probability | NormalizedTransaction | AnomalyScore | Azure ML, OpenAI GPT-4o |
| **Risk Scoring** | Calculate composite risk | NormalizedTransaction + AnomalyScore | CompositeRiskScore | Cosmos DB |
| **Decision** | Determine action (Monitor/Flag/Suspend/Close) | All scores + RAG context | DecisionResult | OpenAI GPT-4o, AI Search |
| **Action Execution** | Execute the decided action | DecisionResult | FraudCase | Cosmos DB, SQL, Communication Services |
| **HITL** | Manage analyst review workflow | FraudCase + DecisionResult | ReviewTask | Durable Functions, Cosmos DB |
| **Closure** | Final account closure & reporting | FraudCase | Report PDF | Blob Storage, Service Bus, OpenAI |

## Risk Scoring Model

The Risk Scoring Agent uses a **hybrid rules engine + ML approach**:

### Signal Weights
- **Velocity Score** (transaction frequency analysis)
- **Geo-Anomaly Score** (location vs. known patterns)
- **Device Risk Score** (known vs. unknown devices)
- **Login Pattern Score** (account age, activity patterns)
- **Behavioral Score** (flag history, risk level history)

### Rules Engine (R001-R005)
| Rule | Condition | Score |
|------|-----------|-------|
| R001 | High-value international CNP transaction | 0.85 |
| R002 | Velocity anomaly + geo-anomaly combo | 0.80 |
| R003 | 3+ anomaly indicators triggered | 0.75 |
| R004 | Unusual hour + no device fingerprint | 0.70 |
| R005 | Transaction amount > $50,000 | 0.90 |

### Final Score Calculation
```
FinalScore = (0.6 × ML_Score) + (0.4 × Rules_Score)
```

### Risk Classification
| Level | Score Range | Action |
|-------|------------|--------|
| Low | < 0.30 | Monitor |
| Medium | 0.30 - 0.60 | Flag |
| High | 0.60 - 0.85 | Suspend |
| Critical | > 0.85 | Close (with HITL) |

## Resilience Patterns

### Polly Policies
- **Retry**: 3 attempts, exponential backoff (2s base) with jitter
- **Circuit Breaker**: Opens after 50% failure ratio over 30-second sampling window
- **Timeout**: 30 seconds per operation

### Idempotency
- Account closure checks current status before executing
- Re-triggered events do not cause duplicate closures
- Correlation IDs track operations end-to-end

### Dead Letter Queue Strategy
- Failed messages after max delivery count (10) → dead-letter queue
- Dedicated monitoring on dead-letter queue for alerting
- Manual replay capability for failed operations

## Non-Functional Requirements

| Requirement | Implementation |
|-------------|----------------|
| Authentication | Azure Managed Identity between all agents |
| Idempotency | Status checks before state changes; correlation ID tracking |
| Audit Trail | Every state transition logged to Azure SQL |
| PII Encryption | Encrypted at rest (Azure default) and in transit (TLS 1.2+) |
| Scalability | Azure Container Apps with auto-scaling (100K+ accounts/day) |
| Monitoring | Application Insights distributed tracing across all agents |

## Deployment

Infrastructure is defined as Bicep templates in `/infra/main.bicep`. Deploy with:

```bash
az deployment group create \
  --resource-group fraud-detection-rg \
  --template-file infra/main.bicep \
  --parameters environment=prod
```
