import Link from 'next/link';
import { publicGet, type PublicJobPage } from '@/lib/server';
import { JobCard, CategoryChips } from '@/components/job-card';
import { cities } from '@/lib/format';

export const dynamic = 'force-dynamic';

export default async function Home() {
  const latest = await publicGet<PublicJobPage>('/api/v1/jobs', { limit: '50' }).catch(() => null);
  const jobs = latest?.items ?? [];
  const open = jobs.length + (latest?.next ? '+' : '');
  return (
    <>
      <section className="hero" aria-labelledby="hero-title">
        <div>
          <h1 id="hero-title">طموحك بلا حدود.</h1>
          <p>اكتشف فرص العمل المناسبة لك، وابدأ رحلتك المهنية اليوم.</p>
          <form action="/jobs" method="get" role="search" aria-label="البحث عن وظيفة">
            <label className="sr-only" htmlFor="hero-q">المسمى الوظيفي أو المهارة</label>
            <input id="hero-q" name="q" className="input" placeholder="المسمى الوظيفي أو المهارة" minLength={2} maxLength={100} />
            <label className="sr-only" htmlFor="hero-city">المدينة</label>
            <input id="hero-city" name="where" className="input" placeholder="المدينة أو العمل عن بُعد" list="hero-cities" maxLength={120} />
            <datalist id="hero-cities">{['عن بُعد', ...cities].map(c => <option key={c} value={c} />)}</datalist>
            <button className="btn" type="submit">ابحث الآن</button>
          </form>
        </div>
        <div className="graphic" aria-hidden="true"><div><strong>{String(open).padStart(2, '0')}</strong><span>فرصة متاحة الآن</span></div></div>
      </section>

      <section className="section" aria-labelledby="latest">
        <div className="section-head row">
          <div><h2 id="latest" style={{ fontSize: 34 }}>أحدث الوظائف</h2><p>فرص مختارة تناسب طموحك</p></div>
          <span className="spacer" />
          <Link href="/jobs" className="btn ghost sm">كل الوظائف</Link>
        </div>
        {latest === null && <div className="alert warn">تعذر تحميل الوظائف حالياً. حاول تحديث الصفحة بعد قليل.</div>}
        {latest && jobs.length === 0 && <div className="card muted">لا توجد وظائف منشورة حالياً. عُد قريباً.</div>}
        <div className="grid-3">{jobs.slice(0, 6).map(j => <JobCard key={j.id} job={j} />)}</div>
      </section>

      <section className="section" aria-labelledby="by-field">
        <h2 id="by-field" className="section-head" style={{ fontSize: 28 }}>استكشف حسب التخصص</h2>
        <CategoryChips />
      </section>

      <section className="section banner" aria-labelledby="employers">
        <div className="text">
          <h2 id="employers">هل تبحث عن مواهب جديدة؟</h2>
          <p className="muted mt-8">أرسل احتياجك الوظيفي إلى إدارة الربيع لتتولى النشر والتوظيف.</p>
        </div>
        <Link href="/employer/requests/new" className="btn dark">أرسل احتياجك الوظيفي</Link>
      </section>
    </>
  );
}
