'use client';
import { Fragment } from 'react';
import { PageHead } from '@/components/ui';

const policies: [string, [string, string][]][] = [
  ['الحسابات والجلسات', [['طول كلمة المرور', '12–128 حرفاً'], ['جلسة الموظفين', '15 دقيقة، بدون تجديد، مع تحقق بخطوتين'], ['جلسة الزوار', 'ملفات تعريف آمنة __Host- مع حماية CSRF'], ['تأكيد البريد', 'إلزامي قبل الدخول']]],
  ['التوظيف', [['نشر الإعلانات', 'من الإدارة فقط بعد اعتماد طلب احتياج'], ['هوية جهة العمل في الإعلان', 'سرية'], ['موافقة مشاركة السيرة', 'cv-sharing-v1، غير محددة مسبقاً'], ['مدة المقابلة', '15–180 دقيقة، حتى 180 يوماً مقدماً']]],
  ['الملفات', [['صيغة السيرة', 'PDF فقط'], ['الحد الأقصى', '5 ميجابايت'], ['الفحص الأمني', 'إلزامي قبل الاستخدام']]],
  ['الخصوصية', [['تصدير البيانات', 'متاح للمستخدم في أي وقت'], ['حذف الحساب', 'بطلب يراجعه فريق الخصوصية'], ['سجل التدقيق', 'إلحاقي فقط ولا يتضمن محتوى السير']]],
];

/** A20 — platform settings (read-only): values are enforced by the API and changed through configuration, not here. */
export default function Settings() {
  return (
    <>
      <PageHead title="الإعدادات" subtitle="سياسات المنصة الحالية. تُدار عبر إعدادات النشر لضمان المراجعة والتدقيق، ولا تُعدّل من الواجهة." />
      <div className="grid-2" style={{ alignItems: 'start' }}>{policies.map(([g, rows]) => (
        <section key={g} className="card"><h2 className="card-title">{g}</h2><dl className="kv">{rows.map(([k, v]) => <Fragment key={k}><dt>{k}</dt><dd>{v}</dd></Fragment>)}</dl></section>
      ))}</div>
    </>
  );
}
