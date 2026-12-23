'use client';
import Link from 'next/link';
import { useState, type FormEvent } from 'react';
import { api, req, type Schemas } from '@/lib/api/client';
import { usePaged } from '@/lib/hooks';
import { cities, num } from '@/lib/format';
import { Empty, Failure, LoadMore, Loading, PageHead } from '@/components/ui';

/** C14 — directory of verified employers that opted in to a public profile. */
export default function Companies() {
  const [draft, setDraft] = useState({ q: '', city: '' });
  const [filters, setFilters] = useState(draft);
  const page = usePaged<Schemas["PublicOrganizationSummary"], string>(cursor => req(() => api.GET('/api/v1/organizations', { params: { query: {
    q: filters.q.trim().length >= 2 ? filters.q.trim() : undefined, city: filters.city || undefined, after: cursor ?? undefined, limit: 18 } } })),
    [filters.q, filters.city]);
  const submit = (e: FormEvent) => { e.preventDefault(); setFilters(draft); };

  return (
    <>
      <PageHead title="الشركات" subtitle="جهات عمل موثقة لدى إدارة الربيع اختارت إظهار ملفها للباحثين عن عمل." />
      <form className="card tight row" onSubmit={submit} role="search" style={{ marginBottom: 18 }}>
        <input className="input" style={{ flex: 2, minWidth: 200 }} aria-label="ابحث باسم الشركة أو القطاع" placeholder="ابحث باسم الشركة أو القطاع"
          value={draft.q} maxLength={100} onChange={e => setDraft({ ...draft, q: e.target.value })} />
        <select className="select" style={{ flex: 1, minWidth: 140 }} aria-label="المدينة" value={draft.city} onChange={e => { const d = { ...draft, city: e.target.value }; setDraft(d); setFilters(d); }}>
          <option value="">كل المدن</option>{cities.map(c => <option key={c}>{c}</option>)}
        </select>
        <button className="btn">بحث</button>
      </form>
      {draft.q.trim().length === 1 && <p className="muted small">اكتب حرفين على الأقل للبحث.</p>}
      {page.loading ? <Loading /> : page.error ? <Failure error={page.error} retry={page.reload} /> : page.items.length === 0 ? (
        <Empty icon="🏢" title="لا توجد شركات مطابقة" text="جرّب كلمة بحث أخرى أو مدينة مختلفة." />
      ) : (
        <>
          <div className="grid-3">
            {page.items.map(o => (
              <Link key={o.id} href={`/companies/${o.id}`} className="job-card">
                <div className="row" style={{ gap: 12 }}>
                  <span className="avatar" aria-hidden>{o.name.trim().charAt(0)}</span>
                  <div><h3 style={{ margin: 0 }}>{o.name}</h3><span className="org">{o.sector ?? 'جهة عمل موثقة'}</span></div>
                </div>
                <span className="meta">{o.city ?? '—'} · {o.openJobs ? `${num(o.openJobs)} وظيفة مفتوحة` : 'لا وظائف مفتوحة حالياً'}</span>
                <span className="more">عرض الملف ←</span>
              </Link>
            ))}
          </div>
          <LoadMore hasMore={page.hasMore} loading={page.loadingMore} onClick={page.loadMore} count={page.items.length} noun="شركة" />
        </>
      )}
    </>
  );
}
