# المعمارية المقترحة

نبدأ بـ Modular Monolith قابل للفصل عند وجود دليل على الحاجة، مع وحدات واضحة وخادم موحد. القرار مقترح وليس تطبيقاً مثبتاً.

```mermaid
flowchart TD
  W[Next.js Web] --> API[ASP.NET Core REST API v1]
  M[Flutter Mobile] --> API
  A[Next.js Admin] --> API
  API --> ID[Identity & Organizations]
  API --> J[Jobs & Search]
  API --> AP[Applications]
  API --> MOD[Moderation & Audit]
  ID --> DB[(PostgreSQL)]
  J --> DB
  AP --> DB
  MOD --> DB
  AP --> S[Private CV Object Storage]
  AP --> O[Transactional Outbox]
  O --> Q[Background Worker]
  Q --> N[Notifications]
  API -. optional .-> R[(Redis)]
```

## حدود الوحدات
- Identity: التسجيل والتحقق والجلسات وإدارة الأدوار.
- Organizations: الشركات والعضويات وملفاتها وعزل المؤسسة.
- Jobs: المسودات والمراجعة والنشر والبحث والتصفية والحفظ.
- Applications: التقديم، اللقطات التاريخية للسيرة، الحالات وسجلها وملاحظات صاحب العمل.
- Moderation: التحقق والبلاغات وإدارة المنصة؛ Audit: سجل حساس؛ Notifications: الأحداث وتفضيلات الإرسال.

## نموذج البيانات المبدئي
```mermaid
erDiagram
  USER ||--o| PROFILE : owns
  USER ||--o{ MEMBERSHIP : has
  ORGANIZATION ||--o{ MEMBERSHIP : contains
  ORGANIZATION ||--o{ JOB : publishes
  USER ||--o{ APPLICATION : submits
  JOB ||--o{ APPLICATION : receives
  APPLICATION ||--o{ STATUS_HISTORY : records
  USER ||--o{ SAVED_JOB : saves
  JOB ||--o{ SAVED_JOB : referenced
  PROFILE ||--o{ DOCUMENT : owns
  USER ||--o{ NOTIFICATION : receives
```
قيود فريدة للتقديم والحفظ لكل مستخدم/وظيفة، مفاتيح أجنبية وفهارس، UTC، بيانات السيرة خاصة، سجل تدقيق. ERD تفصيلي ومخطط هجرات في FND-04.

## تسلسل التقديم
```mermaid
sequenceDiagram
  actor Candidate
  participant UI
  participant API
  participant DB
  participant Worker
  Candidate->>UI: Submit
  UI->>API: POST /api/v1/jobs/{id}/applications + idempotency key
  API->>API: Authenticate, validate ownership and CV
  API->>DB: Transaction: verify job open, insert application + outbox
  DB-->>API: Commit or conflict
  API-->>UI: Application DTO or ProblemDetails
  Worker->>DB: Claim outbox event
  Worker->>DB: Persist notification, mark processed
  UI-->>Candidate: Confirmation only on success
```

## Security and contracts
HTTPS; ASP.NET Core Identity; resource authorization on every protected object; tenant scope from membership, not untrusted IDs; web secure cookies/BFF decision and mobile refresh-token rotation; rate limiting; private object storage with upload validation and quarantine. OpenAPI versioned contracts, pagination and ProblemDetails. No production credentials or real CVs in Git.
