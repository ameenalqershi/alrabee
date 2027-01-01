# QA-07 — دليل ربط الواجهات بالعقد الفعلي

المرجع: contracts/openapi/v1.json بعد إضافة BE-20. هذه وثيقة تسليم للويب والموبايل والإدارة، وليست قبولاً بصرياً أو تغييراً في UI.

## مسارات العمل

| الشاشة / العملية | مسار Bearer الأساسي | الضوابط |
|---|---|---|
| البحث والوظيفة | GET /api/v1/jobs ، GET /api/v1/jobs/{id} | عام، المنشور المتاح فقط؛ cursor بحسب العقد |
| التسجيل والدخول | /api/v1/accounts ، /api/v1/sessions | حساب عام فقط؛ تأكيد البريد، refresh متسلسل |
| الملف والسيرة | /api/v1/candidate/profile ، /api/v1/candidate/cvs | الباحث مالك الملف؛ PDF، فحص، موافقة صريحة |
| المحفوظات | /api/v1/candidate/saved-jobs | الباحث فقط |
| التقديم | POST /api/v1/candidate/jobs/{id}/applications | documentId، consentVersion، coverLetter؛ 201 أو إعادة 200 |
| قائمة طلباتي | GET /api/v1/candidate/applications | ترقيم keyset وفلتر حالة، عنوان الإعلان متاح فقط عند النشر |
| تفاصيل الطلب وتاريخه | /api/v1/candidate/applications/{id} ، /history ، /withdraw | ملكية الطلب، revision؛ لا أسباب إدارية خاصة |
| مقابلات الباحث | /api/v1/candidate/applications/{id}/interviews | استعراض ورد الباحث؛ ليس قرار توظيف |
| الجهات والاحتياج | /api/v1/employer/organizations ، /api/v1/employer/staffing-requests | العضوية الحالية، idempotency، revision، actions |
| مراسلات الاحتياج | /api/v1/employer/staffing-requests/{id}/messages | مع الإدارة فقط، نص بلا بيانات مرشح |
| لوحة الشركة | /api/v1/employer/dashboard | مؤشرات الاحتياجات فقط |
| مصادقة الإدارة | /api/v1/staff/sessions | MFA مستقل؛ لا حساب عام يتحول إلى موظف |
| إدارة الاحتياجات | /api/v1/staff/staffing-requests | ReviewStaffing، القرارات والتاريخ والوارد |
| الإعلانات | /api/v1/staff/jobs | PrepareJob/EditJob/PublishJob/CloseJob وفق العملية؛ والقراءة متاحة أيضاً لـ ManageApplications |
| المرشحون والتقييم | /api/v1/staff/jobs/{job}/candidates | ManageApplications؛ تنزيل CV يتطلب صلاحية إضافية |
| قرارات الطلبات | /api/v1/staff/applications/{id}/decisions | ManageApplications، revision وسبب |
| تنسيق المقابلات | /api/v1/staff/applications/{id}/interviews ، /api/v1/staff/applications/interview-queue | CoordinateInterviews |
| إشعارات الحساب | /api/v1/notifications | المالك فقط |
| البلاغات والخصوصية | /api/v1/reports ، /api/v1/privacy | الطلبات المملوكة؛ مسارات الإدارة منفصلة |
| لوحة ومراقبة الإدارة | /api/v1/staff/dashboard ، /api/v1/staff/operations | صلاحيات متعددة للوحة، ReadAudit للمراقبة |

للمتصفح استخدم المسارات المطابقة المنشورة في العقد: /api/v1/web/... للحساب العام و /api/v1/staff/web/... للإدارة. المسارات العامة للبحث والتفاصيل مشتركة. لا تستبدل staff بـ admin. لا تفترض أن كل GET أو POST له نفس الحقول أو الصلاحيات؛ العقد وتوثيق المرحلة هما المرجع.

## سجل الفجوات المفتوحة
- قائمة **طلباتي** أصبحت متوفرة عبر BE-20 للويب والموبايل؛ يبقى ربطها واختبارها في تطبيقات UI.
- لا توجد قناة مباشرة employer/candidate أو تنزيل CV للشركة؛ هذا قيد منتج مقصود وليس نقصاً.
- لا يوجد إثبات قبول بصري أو دمج فعلي للـ SDK في تطبيقات UI من هذا التغيير. اطلب من وكلاء الواجهات أدلة الترجمة وتشغيل السيناريوهات وتطابق الشاشات والـ RTL وقابلية الوصول.
- QA-03 مغلقة برمجياً بعد PR #60: رحلة توظيف مصادق عليها عبر HTTP/TestServer وPostgreSQL حقيقي، مع إثبات عزل الصلاحيات ورفع CV والتقديم والتنسيق. هذا ليس اختبار واجهة فعلية أو شبكة TLS. المراجعة المستقلة وبيئة staging الخارجية وقبول UI تبقى بوابات مفتوحة. راجع [دليل QA-03](qa03-central-recruitment-http.md).

## معيار تسليم UI
لكل شاشة: سجل معرف Figma، operationId، حالة نجاح، empty/loading/error، فشل الصلاحيات، معالجة 409/429/503، نتيجة الاختبار على إصدار العقد ذاته، ومعرف PR ولقطة/تقرير visual diff. لا قبول جزئي كإصدار كامل. راجع design-handoff.md.

BE-REMOTE: [WorkMode and combined search handoff](work-mode-search.md).

## Web implementation (apps/web)

The web application in `apps/web` implements every approved web screen against this contract; see
`apps/web/README.md` for the route map, the browser security model (same-origin `/api` proxy, CSRF on all
mutations, one-time idempotency keys) and the end-to-end journey test. The local stack is described in
`infra/dev/README.md`.
