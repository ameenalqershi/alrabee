# معمارية الباك إند المنفذة وحدود تكامل الواجهات

الباك إند المنفذ Modular Monolith بأربع طبقات C#/.NET 10: Domain، Application، Infrastructure، API. الخادم موحد مع وحدات وظيفية، PostgreSQL/EF Core وتخزين PDF خاص على نظام الملفات. واجهات Next.js وFlutter في المخطط تمثل حدود التكامل المستهدفة وليست قبولاً لتطبيقاتها. Redis اختياري وغير مطلوب للتشغيل المثبت.

```mermaid
flowchart TD
  W[Next.js Web] --> API[ASP.NET Core REST API v1]
  M[Flutter Mobile] --> API
  A[Next.js Admin] --> API
  API --> ID[Identity & Organizations]
  API --> SR[Staffing Requests & Review]
  API --> J[Admin Jobs & Public Search]
  SR --> DB
  SR --> J
  API --> AP[Applications]
  API --> MOD[Moderation & Audit]
  ID --> DB[(PostgreSQL)]
  J --> DB
  AP --> DB
  MOD --> DB
  AP --> S[Private CV Filesystem]
  AP --> O[Transactional Outbox]
  O --> Q[Background Worker]
  Q --> N[Notifications]
  API --> T[OpenTelemetry]
  T --> C[Collector]
  C --> P[Prometheus]
```

## حدود الوحدات
- Identity: التسجيل والتحقق والجلسات وإدارة الأدوار.
- Organizations: الشركات والعضويات وملفاتها وعزل المؤسسة.
- Staffing Requests: احتياج صاحب العمل منفصل عن الإعلان؛ الإدارة تراجع وتطلب استكمالاً أو تعتمد أو ترفض؛ لا نشر تلقائي.
- Jobs: الإدارة وحدها تعد وتعدل وتنشر وتغلق الإعلان من احتياج معتمد؛ البحث والحفظ للباحث.
- Applications: التقديم، اللقطات التاريخية للسيرة، الحالات وسجلها وملاحظات إدارة الربيع الداخلية؛ لا وصول لصاحب العمل إلى المرشحين.
- Moderation: التحقق والبلاغات وإدارة المنصة؛ Audit: سجل حساس؛ Notifications: الأحداث وتفضيلات الإرسال.

## نموذج البيانات المختصر (ليس ERD كاملاً)
```mermaid
erDiagram
  USER ||--o| PROFILE : owns
  USER ||--o{ MEMBERSHIP : has
  ORGANIZATION ||--o{ MEMBERSHIP : contains
  ORGANIZATION ||--o{ STAFFING_REQUEST : submits
  STAFFING_REQUEST ||--o{ STAFFING_DECISION : records
  STAFFING_REQUEST ||--o{ JOB : source_for
  ORGANIZATION ||--o{ JOB : associated_with
  USER ||--o{ STAFFING_DECISION : admin_actor
  USER ||--o{ APPLICATION : submits
  JOB ||--o{ APPLICATION : receives
  APPLICATION ||--o{ STATUS_HISTORY : records
  USER ||--o{ SAVED_JOB : saves
  JOB ||--o{ SAVED_JOB : referenced
  USER ||--o{ DOCUMENT : owns
  USER ||--o{ NOTIFICATION : receives
```
قيود فريدة للتقديم والحفظ لكل مستخدم/وظيفة، مفاتيح أجنبية وفهارس، UTC، بيانات السيرة خاصة، سجل تدقيق. المخطط يختصر العلاقات الوظيفية؛ المخطط الفعلي في EF Core migrations وModelSnapshot يتضمن 38 جدولاً و23 هجرة حتى PR #37.

## تسلسل التقديم
```mermaid
sequenceDiagram
  actor Candidate
  participant UI
  participant API
  participant DB
  participant Worker
  Candidate->>UI: Submit
  UI->>API: POST /api/v1/candidate/jobs/{id}/applications
  API->>API: Authenticate, validate ownership and CV
  API->>DB: Transaction: verify job open, insert application + outbox
  DB-->>API: Commit or conflict
  API-->>UI: Application DTO or ProblemDetails
  Worker->>DB: Claim outbox event
  Worker->>DB: Persist notification, mark processed
  UI-->>Candidate: Confirmation only on success
```

## Security and contracts
HTTPS; opaque public and staff sessions, ASP.NET Core password hashing; resource authorization on every protected object; tenant scope from membership, not untrusted IDs; web secure cookies/BFF decision and mobile refresh-token rotation; rate limiting; private filesystem storage with upload validation and quarantine. OpenAPI versioned contracts, pagination and ProblemDetails. No production credentials or real CVs in Git.

## قاعدة الصلاحيات المركزية
راجع [قرار المنتج](centralized-recruitment.md). لا يملك أي صاحب عمل أو عضو شركة صلاحيات نشر أو إدارة المرشحين؛ فرض الصلاحيات في API والتطبيق وليس إخفاء الأزرار فقط.

[دليل التسليم والتأهيل](backend-handoff-ar.md).
