'use client';
import { useRouter, useSearchParams } from 'next/navigation';
import { useEffect, useState, type FormEvent } from 'react';
import { api, req, type Schemas } from '@/lib/api/client';
import { usePaged } from '@/lib/hooks';
import { employmentTypes, workModes, categories, cities, counted } from '@/lib/format';
import { JobCard } from '@/components/job-card';
import { Empty, Failure, Loading, PageHead, Select } from '@/components/ui';

type Cursor = Schemas['PublicJobCursor'];
const since: Record<string, number> = { day: 1, week: 7, month: 30 };

export default function JobsExplorer() {
  const params = useSearchParams();
  const router = useRouter();
  const where = params.get('where') ?? '';
  const filters = {
    q: (params.get('q') ?? '').slice(0, 100),
    city: params.get('city') ?? (where && where !== 'عن بُعد' ? where : ''),
    workMode: params.get('workMode') ?? (where === 'عن بُعد' ? 'Remote' : ''),
    employmentType: params.get('employmentType') ?? '',
    category: params.get('category') ?? '',
    experienceYears: params.get('experienceYears') ?? '',
    posted: params.get('posted') ?? '',
  };
  const [draft, setDraft] = useState(filters);
  const [filtersOpen, setFiltersOpen] = useState(false);
  const key = JSON.stringify(filters);
  useEffect(() => setDraft(filters), [key]); // eslint-disable-line react-hooks/exhaustive-deps

  const page = usePaged<Schemas['PublicJobSummary'], Cursor>(async cursor => {
    const days = since[filters.posted];
    const r = await req(() => api.GET('/api/v1/jobs', { params: { query: {
      q: filters.q.trim().length >= 2 ? filters.q.trim() : undefined,
      city: filters.city ? [filters.city] : undefined,
      workMode: filters.workMode ? [filters.workMode] : undefined,
      employmentType: filters.employmentType ? [filters.employmentType] : undefined,
      category: filters.category ? [filters.category] : undefined,
      experienceYears: filters.experienceYears ? Number(filters.experienceYears) : undefined,
      publishedSince: days ? new Date(Date.now() - days * 86400000).toISOString() : undefined,
      beforePublishedAt: cursor?.publishedAt, beforeId: cursor?.id, limit: 12,
    } as never } }));
    return { items: r.items, next: (r.next as Cursor | null) ?? null };
  }, [key]);

  function apply(e?: FormEvent) {
    e?.preventDefault();
    const q = new URLSearchParams();
    for (const [k, v] of Object.entries(draft)) if (v) q.set(k, v);
    router.push(`/jobs${q.size ? '?' + q : ''}`);
  }
  const set = (k: keyof typeof draft) => (e: { target: { value: string } }) => setDraft(d => ({ ...d, [k]: e.target.value }));
  const active = Object.values(filters).some(Boolean);

  return (
    <>
      <PageHead title="استكشف الوظائف" subtitle="ابحث حسب المجال والموقع ونوع العمل" />
      <form className="search-bar" role="search" onSubmit={apply}>
        <label className="sr-only" htmlFor="q">المسمى الوظيفي</label>
        <input id="q" className="input" placeholder="المسمى الوظيفي" value={draft.q} onChange={set('q')} maxLength={100} />
        <label className="sr-only" htmlFor="city">المدينة</label>
        <input id="city" className="input" placeholder="المدينة" value={draft.city} onChange={set('city')} list="cities" maxLength={120} />
        <datalist id="cities">{cities.map(c => <option key={c} value={c} />)}</datalist>
        <button className="btn" style={{ minWidth: 160 }}>بحث</button>
      </form>
      {draft.q.trim().length === 1 && <p className="muted small">اكتب حرفين على الأقل للبحث بالمسمى.</p>}
      <div className="filters-layout">
        <div>
          <div className="row" style={{ marginBottom: 16 }}>
            <span className="muted" aria-live="polite">{page.loading ? 'جارٍ البحث…' : page.hasMore ? `المعروض ${counted(page.items.length, 'job')} ويوجد المزيد` : page.items.length ? `النتائج: ${counted(page.items.length, 'job')}` : 'لا توجد نتائج'}</span>
            {active && <button className="btn link small" onClick={() => router.push('/jobs')}>مسح كل الفلاتر</button>}
          </div>
          {page.loading ? <Loading rows={4} /> : page.error ? <Failure error={page.error} retry={page.reload} /> :
            page.items.length === 0 ? (
              <Empty title="لا توجد وظائف مطابقة" text="جرّب كلمات أخرى أو وسّع الموقع الجغرافي." action={<button className="btn" onClick={() => router.push('/jobs')}>إعادة البحث</button>} />
            ) : (
              <>
                <div className="grid-2">{page.items.map(j => <JobCard key={j.id} job={j} />)}</div>
                {page.hasMore && <div className="row mt-24" style={{ justifyContent: 'center' }}>
                  <button className="btn ghost" onClick={page.loadMore} disabled={page.loadingMore}>{page.loadingMore && <span className="spinner" />}عرض المزيد من الوظائف</button>
                </div>}
              </>
            )}
        </div>
        <form className={`card filters form ${filtersOpen ? 'open' : ''}`} onSubmit={e => { apply(e); setFiltersOpen(false); }} aria-label="تصفية النتائج">
          <div className="filters-head"><h2 style={{ margin: 0 }}>تصفية النتائج</h2>
            <button type="button" className="btn ghost small filters-toggle" aria-expanded={filtersOpen} onClick={() => setFiltersOpen(!filtersOpen)}>{filtersOpen ? 'إخفاء' : 'إظهار الفلاتر'}</button></div>
          <Select label="نوع العمل" value={draft.workMode} onChange={set('workMode')} placeholder="الكل" options={Object.entries(workModes)} />
          <Select label="نوع الدوام" value={draft.employmentType} onChange={set('employmentType')} placeholder="الكل" options={Object.entries(employmentTypes)} />
          <Select label="المجال" value={draft.category} onChange={set('category')} placeholder="كل المجالات" options={categories.map(c => [c, c])} />
          <Select label="مستوى الخبرة" value={draft.experienceYears} onChange={set('experienceYears')} placeholder="أي مستوى"
            options={[['0', 'بدون خبرة'], ['1', 'سنة واحدة على الأقل'], ['3', '3 سنوات على الأقل'], ['5', '5 سنوات على الأقل'], ['10', '10 سنوات على الأقل']]}
            hint="تظهر الوظائف التي لا يتجاوز حدها الأدنى للخبرة خبرتك." />
          <Select label="تاريخ النشر" value={draft.posted} onChange={set('posted')} placeholder="أي وقت"
            options={[['day', 'آخر 24 ساعة'], ['week', 'آخر 7 أيام'], ['month', 'آخر 30 يوماً']]} />
          <button className="btn dark block" type="submit">تطبيق الفلاتر</button>
        </form>
      </div>
    </>
  );
}
