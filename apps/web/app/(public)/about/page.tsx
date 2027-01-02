import Link from 'next/link';
export const metadata = { title: 'من نحن — الربيع' };
const steps = [
  ['يرسل صاحب العمل احتياجه', 'تصل طلبات الاحتياج الوظيفي إلى إدارة الربيع مباشرة، ولا تُنشر أي وظيفة دون مراجعة.'],
  ['تراجع الإدارة وتنشر', 'يصيغ فريق التوظيف الإعلان بمعايير واضحة وينشره باسم الربيع مع الحفاظ على سرية جهة العمل.'],
  ['يتقدم الباحثون بأمان', 'تُفحص السير الذاتية أمنياً وتبقى لدى موظفي التوظيف المخولين فقط.'],
  ['متابعة حتى التعيين', 'فرز وتقييم ومقابلات وإشعارات بكل تحديث حتى القرار النهائي.'],
];
export default function About() {
  return (
    <div className="stack" style={{ gap: 24 }}>
      <section className="hero" style={{ minHeight: 0 }}>
        <div><h1>توظيف مركزي موثوق</h1><p>الربيع منصة توظيف تديرها إدارة مختصة تربط أصحاب العمل بالكفاءات المناسبة بعناية وخصوصية.</p></div>
      </section>
      <section>
        <h2>كيف نعمل</h2>
        <div className="grid-4">{steps.map(([t, d], i) => (
          <div key={t} className="card"><span className="count-pill" style={{ display: 'inline-block', lineHeight: '24px', minWidth: 24 }}>{i + 1}</span><h3>{t}</h3><p className="muted">{d}</p></div>
        ))}</div>
      </section>
      <section className="banner">
        <div><h2 style={{ margin: 0 }}>لديك احتياج وظيفي؟</h2><p style={{ margin: 0 }}>أرسل طلبك وسيتواصل معك فريق الإدارة.</p></div>
        <Link className="btn" href="/register?kind=Employer">ابدأ الآن</Link>
      </section>
    </div>
  );
}
