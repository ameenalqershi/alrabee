# بيئة التطوير المحلية — FND-03

المتطلبات: Docker Engine / Docker Desktop + Compose v2. هذه بيئة تطوير فقط؛ ليست وصفة نشر إنتاجية.

من جذر المستودع:
```sh
cp infra/.env.example infra/.env
# Edit infra/.env: set a strong unique POSTGRES_PASSWORD.
docker compose --env-file infra/.env -f infra/compose.yaml up --build -d
curl --fail http://127.0.0.1:8080/health/live
curl --fail http://127.0.0.1:8080/health/ready
curl --fail http://127.0.0.1:8080/api/v1/service
docker compose --env-file infra/.env -f infra/compose.yaml down
```

PowerShell: `Copy-Item infra/.env.example infra/.env` ثم أوامر Compose نفسها؛ استخدم curl.exe لفحص HTTP.

- PostgreSQL 17 غير مكشوف على المضيف؛ API على loopback فقط؛ المنفذ قابل للتعديل.
- صورة API متعددة المراحل، runtime غير root، filesystem للقراءة فقط باستثناء tmpfs وتخزين خاص.
- يتم تمرير سر قاعدة البيانات من البيئة المحلية، ولا تطبع قيمته أو ترفع ملف .env. لا يعد هذا بديلاً عن secret manager في الإنتاج.
- Named volumes تحفظ قاعدة البيانات ومجلد الملفات الخاص عبر إعادة إنشاء الحاويات. لا تستخدم down -v إلا عند حذف بيانات تطوير مقصود.
- ملفات السير ليست قابلة للتنزيل أو الرفع بعد: هذا مجرد تخزين خاص واختبار إمكانية القراءة والكتابة. واجهة الملفات والصلاحيات والفحص الأمني في BE-04/BE-16.
- readiness يفحص SELECT 1 ببيانات الاتصال الفعلية ويكتب/يقرأ/يحذف ملف اختبار عشوائي. liveness مستقل. عند تشغيل API دون Compose، تبقى الاعتماديات معطلة افتراضياً لتطوير الاختبارات؛ يجب تفعيلها بإعدادات التشغيل عند الحاجة.
- Redis غير مطلوب في المرحلة الحالية. الهجرات وEF Core في FND-04؛ لا بيانات توظيف جاهزة بعد.
- الاختبار الآلي `infra/smoke.sh` يستخدم مشروع Compose مؤقتاً وبيانات اصطناعية، ويحذف حاوياته ووحداته الخاصة فقط. يحتاج Bash وcurl وopenssl.

