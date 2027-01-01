'use client';
import Link from 'next/link';
import { api, req } from '@/lib/api/client';
import { useAsync } from '@/lib/hooks';
import { applicationStatus, ago, num } from '@/lib/format';
import { Empty, Failure, Loading, PageHead, RecordCard, Stat, StatusBadge } from '@/components/ui';

/** C26 / 14:177 — candidate home: progress counters, latest applications and profile completeness. */
export default function CandidateHome() {
  const data = useAsync(async () => {
    const [apps, profile, cvs, saved, notes] = await Promise.all([
      req(() => api.GET('/api/v1/web/candidate/applications', { params: { query: { limit: 50 } } })),
      req(() => api.GET('/api/v1/web/candidate/profile')),
      req(() => api.GET('/api/v1/web/candidate/cvs')),
      req(() => api.GET('/api/v1/web/candidate/saved-jobs', { params: { query: { limit: 50 } } })),
      req(() => api.GET('/api/v1/web/notifications', { params: { query: { limit: 5 } } })),
    ]);
    return { apps, profile, cvs, saved, notes };
  }, []);
  if (data.loading) return <Loading rows={4} />;
  if (data.error) return <Failure error={data.error} retry={data.reload} />;
  const { apps, profile, cvs, saved, notes } = data.data!;
  const active = apps.items.filter(a => ['Submitted', 'Review', 'Interview'].includes(a.status));
  const checks = [
    [!!profile.headline, 'المسمى المهني', '/candidate/profile'],
    [!!profile.summary, 'النبذة', '/candidate/profile'],
    [!!profile.city, 'المدينة', '/candidate/profile'],
    [profile.experience.length > 0, 'الخبرات', '/candidate/profile?tab=experience'],
    [profile.education.length > 0, 'التعليم', '/candidate/profile?tab=education'],
    [profile.skills.length > 0, 'المهارات', '/candidate/profile?tab=skills'],
    [cvs.some(c => c.status === 'Clean'), 'سيرة ذاتية جاهزة', '/candidate/cvs'],
  ] as const;
  const pct = Math.round((checks.filter(c => c[0]).length / checks.length) * 100);
  return (
    <>
      <PageHead title={`مرحباً ${profile.displayName ?? ''}`} subtitle="تابع طلباتك وأكمل ملفك لزيادة فرصك." actions={<Link className="btn" href="/jobs">تصفح الوظائف</Link>} />
      <div className="grid-4" style={{ marginBottom: 20 }}>
        <Stat label="طلبات نشطة" value={num(active.length)} href="/candidate/applications" />
        <Stat label="دعوات مقابلة" value={num(apps.items.filter(a => a.status === 'Interview').length)} href="/candidate/interviews" />
        <Stat label="وظائف محفوظة" value={num(saved.items.length)} href="/candidate/saved" />
        <Stat label="إشعارات غير مقروءة" value={num(notes.unreadCount)} href="/candidate/notifications" />
      </div>
      <div className="grid-2" style={{ alignItems: 'start' }}>
        <section className="card">
          <div className="section-head"><h2 className="card-title">أحدث الطلبات</h2><Link href="/candidate/applications" className="small">عرض الكل</Link></div>
          {apps.items.length === 0 ? <Empty icon="📄" title="لم تقدّم على أي وظيفة بعد" action={<Link className="btn" href="/jobs">ابحث عن وظيفة</Link>} /> : (
            <div className="stack">{apps.items.slice(0, 4).map(a => (
              <RecordCard key={a.id} href={`/candidate/applications/${a.id}`} title={a.jobTitle ?? 'إعلان لم يعد منشوراً'} meta={`آخر تحديث ${ago(a.updatedAt)}`} tag={<StatusBadge map={applicationStatus} value={a.status} />} />
            ))}</div>
          )}
        </section>
        <section className="card">
          <h2 className="card-title">اكتمال الملف المهني</h2>
          <div className="progress" role="progressbar" aria-valuenow={pct} aria-valuemin={0} aria-valuemax={100} aria-label="نسبة اكتمال الملف"><span style={{ width: `${pct}%` }} /></div>
          <p className="bold">{pct}%</p>
          <ul className="checklist">{checks.map(([ok, label, href]) => (
            <li key={label} className={ok ? 'done' : ''}>{ok ? '✓' : '○'} {ok ? label : <Link href={href}>أضف {label}</Link>}</li>
          ))}</ul>
        </section>
      </div>
    </>
  );
}
