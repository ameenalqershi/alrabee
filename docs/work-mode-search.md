# BE-REMOTE — عقد تسليم البحث وأنماط العمل
مرجع التصميم: ملف ALRABEE-Import.fig وتحليل decoded.json؛ الشاشة 1:15 الرئيسية و1:73 استكشاف الوظائف. التنفيذ لا يغير الواجهات ولا سياسة النشر المركزي.

## البيانات والتوافق
workMode: string أو null. القيم الدقيقة OnSite وRemote وHybrid. null = غير محدد، لا افتراض للسجلات السابقة. City مستقل عن employmentType وworkMode. في الكتابات الجديدة city نص مطلوب، ويجوز "" فقط إذا أرسل WorkMode=Remote. الوظائف البعيدة ذات النطاق الجغرافي تظهر عند مطابقة city، أما Remote غير المقيد بمدينة فيظهر عند حذف فلتر المدينة فقط. لا تستخدم قيمة وهمية مثل Worldwide أو Remote كمدينة.
في تعديل الإعلان أو توضيح الاحتياج، حذف workMode أو null يحافظ على النمط المسجل؛ لا مسح صامت لقيمة معروفة. لإضافة أو تغيير النمط أرسل قيمة صريحة. إذا كانت المدينة فارغة يجب إرسال Remote صراحة حتى في التعديل. إنشاء دون workMode مسموح للتوافق ويخزن null. تفضيلات الباحث ضمن JSON الملف الشخصي: workMode اختياري، remote القديم باقٍ؛ عند وجود نمط صريح يعكس remote قيمة Remote فقط. عند غياب النمط، boolean القديم يبقى دون استنتاج OnSite/Remote. PUT profile استبدال كامل؛ يجب على العميل الجديد إعادة إرسال التفضيلات كما استلمها. عميل قديم لا يرسل workMode قد يعيدها إلى null، وليس نمطاً مفترضاً.
Staffing idempotency: البصمة القديمة محفوظة عند غياب النمط؛ تغيير النمط مع مفتاح التكرار نفسه يُرفض 409.

## API المتأثر
- GET /api/v1/jobs؛ q, city[], workMode[], employmentType[], category[], experienceYears, publishedSince, limit, beforeId, beforePublishedAt.
- GET /api/v1/jobs/{id}؛ workMode والبيانات المنظمة. Remote يعيد jobLocationType=TELECOMMUTE ولا يدّعي موقعاً حضورياً؛ applicantLocationRequirements عند وجود city فقط. hiringOrganization.name يظل Confidential.
- GET /api/v1/{web/}candidate/saved-jobs؛ job.workMode ضمن الوظائف المتاحة؛ غير المتاحة تبقى job=null.
- POST /api/v1/{web/}employer/staffing-requests وPOST /api/v1/{web/}employer/staffing-requests/{id}/actions (Clarify)؛ details.workMode. قوائم/تفاصيل الاحتياجات وقرارات الإدارة تعيد الحقل.
- POST /api/v1/staff/{web/}jobs وPUT /api/v1/staff/{web/}jobs/{id}؛ details.workMode. قوائم/تفاصيل وقرارات الإعلانات تعيد الحقل. الصلاحيات الحالية دون تغيير.
- GET/PUT /api/v1/{web/}candidate/profile؛ preferences.workMode.
لا مسارات إضافية ولا صلاحيات نشر لصاحب العمل.

## الفلاتر
أرسل كل عنصر كمعامل متكرر، OpenAPI style=form/explode=true. القيمة المفردة في URL القديم تعمل؛ SDK المولد الجديد يستقبل مصفوفة للفئات الأربع، وهذا تغيير على مستوى توقيع الدالة المولدة. لا CSV.
```http
GET /api/v1/jobs?q=Developer&city=عدن&city=صنعاء&workMode=Remote&workMode=Hybrid&employmentType=FullTime&employmentType=Contract&category=تقنية&experienceYears=3&publishedSince=2026-01-01T00:00:00Z&limit=20
```
AND بين الفئات، OR داخل الفئة؛ تطبيع عربي قائم للمدينة والتخصص والنص. حد 10 عناصر خام لكل فئة قبل إزالة المكرر، 100 حرف للنص و120 للمدينة والتخصص، خبرة 0–50 (الحد الأدنى المعروف للإعلان <= خبرة الباحث)، صفحة 1–50 افتراضياً 20. لا فلتر = جميع القيم المؤهلة بما فيها null. فلتر نمط يستبعد null. لا نتائج = items:[] وnext:null. لا معاملات cursor منفردة، ولا تكرار المعاملات العددية أو النصية المفردة. 400 للمدخلات غير الصالحة، 404 لتفاصيل غير متاحة، 401/403 حسب الصلاحيات المحمية، 409 لتعارض المراجعة/التكرار. استخدم URL encoding.
Pagination: publishedAt تنازلي ثم id تنازلي؛ أعد نفس الفلاتر وأرسل next.publishedAt كـ beforePublishedAt وnext.id كـ beforeId. لا snapshot متعدد الصفحات؛ تغير الإتاحة بين الطلبات قد يغير النتائج.

## أمثلة اصطناعية للعقد
```json
{"staffingRequestId":"11111111-1111-4111-8111-111111111111","details":{"title":"Developer","description":"Synthetic","city":"عدن","employmentType":"FullTime","workMode":"Remote","category":"تقنية","minimumExperienceYears":3},"reason":"Synthetic preparation"}
```
```json
{"items":[{"id":"22222222-2222-4222-8222-222222222222","title":"Developer","city":"عدن","employmentType":"FullTime","workMode":"Remote","publishedAt":"2026-01-01T00:00:00Z","expiresAt":null,"category":"تقنية","minimumExperienceYears":3}],"next":null}
```
غير المقيد جغرافياً: details.city="" وdetails.workMode="Remote". لا تعرض اسم جهة أو معرّفها أو بيانات اتصالها من الحقول العامة. UI يقرأ null على أنه غير محدد ويستخدم "عن بعد — غير مقيد بمدينة" عند Remote وcity فارغة.

## قاعدة البيانات والأداء
Migration 20261208211133_WorkModeSearch: عمودان nullable وقيدا enum ونطاق المدينة لكل جدول وفهرس جزئي IX_Jobs_WorkMode_PublishedAt_Id. 24 هجرة/38 جدولاً. لا backfill. الرجوع للهجرة 23 يحذف بيانات نمط العمل؛ لا ترحيل إنتاجي أو downgrade دون خطة ونسخة معتمدة.
اختبار PostgreSQL 16 محلي 1/1 (27 ثانية)، يتضمن 5000 إعلان اصطناعي واختبار OR/AND، null، النطاق غير المقيد، الترقيم، الظهور، إدارة الاحتياج والإعلان والتفضيلات. EXPLAIN ANALYZE لاستعلام EF المرسل فعلياً مع المعاملات: Index Scan IX_Jobs_WorkMode_PublishedAt_Id؛ planning 0.711ms وexecution 0.078ms لفلتر Remote الانتقائي في هذه البيئة. ليست قياساً لسعة الإنتاج أو كل تركيبة فلاتر. تحقق من أحدث CI والعقود المولدة قبل القبول. مراجعة مستقلة مطلوبة.
