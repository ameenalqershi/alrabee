import Link from 'next/link';
import { notFound } from 'next/navigation';
import { publicGet } from '@/lib/server';
import { date, isUuid, num, employmentTypes, workModes } from '@/lib/format';
import type { components } from '@/lib/api/schema';

type Profile = components['schemas']['PublicOrganizationProfile'];

async function load(id: string) {
  if (!isUuid(id)) return null;
  return publicGet<Profile>(`/api/v1/organizations/${id}`);
}

export async function generateMetadata({ params }: { params: Promise<{ id: string }> }) {
  const p = await load((await params).id);
  return { title: p ? `${p.organization.name} — الربيع` : 'الشركة غير موجودة — الربيع' };
}

/** C15 — public company profile with its currently open advertisements. */
export default async function Company({ params }: { params: Promise<{ id: string }> }) {
  const p = await load((await params).id);
  if (!p) notFound();
  const o = p.organization;
  return (
    <div className="stack" style={{ gap: 20 }}>
      <Link href="/companies" className="btn link small" style={{ alignSelf: 'flex-start' }}>→ كل الشركات</Link>
      <section className="card row" style={{ gap: 18, alignItems: 'center' }}>
        <span className="avatar lg" aria-hidden>{o.name.trim().charAt(0)}</span>
        <div style={{ flex: 1 }}>
          <h1 style={{ margin: 0 }}>{o.name}</h1>
          <p className="muted" style={{ margin: '4px 0 0' }}>{[o.sector, o.city].filter(Boolean).join(' · ') || 'جهة عمل موثقة'}</p>
        </div>
        <span className="badge ok">موثقة</span>
        {o.website && <a className="btn ghost" href={o.website} target="_blank" rel="noopener noreferrer nofollow">الموقع الإلكتروني ↗</a>}
      </section>
      <div className="grid-2" style={{ alignItems: 'start' }}>
        <section className="card">
          <h2 className="card-title">نبذة عن الشركة</h2>
          <p className="pre" style={{ margin: 0 }}>{p.summary || 'لم تضف الشركة نبذة بعد.'}</p>
        </section>
        <section className="card">
          <h2 className="card-title">الوظائف المفتوحة ({num(o.openJobs)})</h2>
          {p.jobs.length === 0 ? <p className="muted">لا توجد وظائف مفتوحة حالياً لدى هذه الشركة.</p> : (
            <div className="stack">
              {p.jobs.map(j => (
                <Link key={j.id} href={`/jobs/${j.id}`} className="record">
                  <span className="bold">{j.title}</span>
                  <span className="muted small">{j.city} · {employmentTypes[j.employmentType as keyof typeof employmentTypes] ?? j.employmentType}{j.workMode && j.workMode !== 'None' ? ` · ${workModes[j.workMode as keyof typeof workModes] ?? ''}` : ''} · نُشرت {date(j.publishedAt)}</span>
                </Link>
              ))}
            </div>
          )}
        </section>
      </div>
      <p className="muted small">يتم التوظيف عبر إدارة الربيع؛ تُراجع الطلبات من موظفي التوظيف المخولين ولا تُرسل السير الذاتية مباشرة إلى جهة العمل.</p>
    </div>
  );
}
