# ALRABEE | الربيع
منصة وساطة توظيف عربية مركزية: يرسل صاحب العمل احتياجه إلى إدارة الربيع، والإدارة وحدها تعد الإعلانات وتنشرها وتدير طلبات التوظيف.

**الحالة:** تم تأسيس Backend وPostgreSQL وعقود API؛ وظائف الأعمال والصلاحيات المركزية قيد التخطيط والتنفيذ.

- [لوحة Trello](https://trello.com/b/ttF40Klr)
- [Figma — 170 شاشة نشطة](https://www.figma.com/design/hmUQWqFFLdPFgC8x1425fN)
- [Architecture](docs/architecture.md) · [Development](docs/development.md) · [Agent rules](AGENTS.md) · [Roadmap](docs/roadmap.md)

## نموذج المنتج
[قرار الوساطة المركزية](docs/centralized-recruitment.md) يلغي نموذج النشر المباشر القديم. لا وصول لصاحب العمل إلى المرشحين أو CV عبر حسابه.

## التقنيات
C# / .NET 10 LTS / ASP.NET Core / EF Core / PostgreSQL؛ Next.js وTypeScript للويب والإدارة؛ Flutter وDart للموبايل. OpenAPI، Docker، GitHub Actions، xUnit، Playwright وGolden Tests. Redis اختياري.

## البداية
راجع Trello واختر بطاقة محددة؛ أنشئ فرع `feature/<task-id>` من أحدث main؛ لا تكتب في مجلدات وكيل آخر. Backend الأساسي قابل للبناء؛ WEB-00 وMOB-00 وADM-01 مخصصة لوكيل الواجهات المستقل.

License: proprietary/private pending owner decision; no open-source license has been granted.
