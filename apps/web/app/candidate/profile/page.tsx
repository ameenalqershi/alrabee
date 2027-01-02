'use client';
import { useRouter, useSearchParams } from 'next/navigation';
import { Suspense, useEffect, useState, type FormEvent } from 'react';
import { api, req, ApiError, type Schemas } from '@/lib/api/client';
import { useAsync, errorText } from '@/lib/hooks';
import { cities, employmentTypes, workModes, date } from '@/lib/format';
import { Alert, Confirm, Failure, Loading, PageHead, Select, Submit, TextArea, TextInput, useToast } from '@/components/ui';

type Profile = Schemas['ProfileResponse'];
type Exp = Schemas['ExperienceEntry'];
type Edu = Schemas['EducationEntry'];
type Tab = 'basic' | 'experience' | 'education' | 'skills';
const tabs: [Tab, string][] = [['basic', 'البيانات الأساسية'], ['experience', 'الخبرات'], ['education', 'التعليم'], ['skills', 'المهارات والتفضيلات']];
const today = () => new Date().toISOString().slice(0, 10);

/** C18–C21 — candidate profile. The API replaces the whole profile with optimistic concurrency (version). */
function ProfileEditor() {
  const params = useSearchParams();
  const router = useRouter();
  const tab = (tabs.find(t => t[0] === params.get('tab'))?.[0] ?? 'basic') as Tab;
  const toast = useToast();
  const loaded = useAsync(() => req(() => api.GET('/api/v1/web/candidate/profile')), []);
  const [p, setP] = useState<Profile>();
  const [dirty, setDirty] = useState(false);
  const [pending, setPending] = useState(false);
  const [error, setError] = useState<string>();
  useEffect(() => { if (loaded.data) { setP(loaded.data); setDirty(false); } }, [loaded.data]);
  useEffect(() => {
    if (!dirty) return;
    const warn = (e: BeforeUnloadEvent) => { e.preventDefault(); };
    window.addEventListener('beforeunload', warn); return () => window.removeEventListener('beforeunload', warn);
  }, [dirty]);

  if (loaded.loading || (!p && !loaded.error)) return <Loading />;
  if (loaded.error) return <Failure error={loaded.error} retry={loaded.reload} />;
  const profile = p!;
  const update = (patch: Partial<Profile>) => { setP({ ...profile, ...patch }); setDirty(true); };

  async function save(next: Profile = profile) {
    setPending(true); setError(undefined);
    try {
      const saved = await req(() => api.PUT('/api/v1/web/candidate/profile', { body: {
        version: next.version, displayName: next.displayName?.trim() || undefined, headline: next.headline?.trim() || null, summary: next.summary?.trim() || null,
        city: next.city || null, experience: next.experience, education: next.education, skills: next.skills, preferences: next.preferences,
      } }));
      setP(saved); setDirty(false); toast('تم حفظ الملف المهني');
      return true;
    } catch (e) {
      setError(e instanceof ApiError && e.status === 409 ? 'عُدّل ملفك من نافذة أخرى. حدّث الصفحة لتحميل آخر نسخة ثم أعد التعديل.'
        : errorText(e, { 400: 'بعض الحقول غير صالحة: تحقق من الأطوال والتواريخ (لا تكون في المستقبل، والنهاية بعد البداية).' }));
      return false;
    } finally { setPending(false); }
  }

  return (
    <>
      <PageHead title="ملفي المهني" subtitle="يظهر ملفك لموظفي التوظيف المخولين عند مراجعة طلباتك فقط." />
      <nav className="tabs" aria-label="أقسام الملف">
        {tabs.map(([k, l]) => <a key={k} href={`?tab=${k}`} aria-current={k === tab ? 'page' : undefined}
          onClick={e => { e.preventDefault(); router.replace(`/candidate/profile?tab=${k}`, { scroll: false }); }}>{l}</a>)}
      </nav>
      {dirty && <Alert tone="warn">لديك تعديلات غير محفوظة.</Alert>}
      {error && <Alert>{error}</Alert>}
      {tab === 'basic' && <Basic p={profile} update={update} save={() => save()} pending={pending} />}
      {tab === 'experience' && <Entries<Exp> title="الخبرات العملية" max={30} items={profile.experience} pending={pending}
        empty={{ employer: '', title: '', start: '', end: null, description: null }}
        describe={x => ({ title: x.title ?? '', sub: `${x.employer ?? ''} · ${date(x.start)} – ${x.end ? date(x.end) : 'حتى الآن'}`, body: x.description })}
        commit={items => { const n = { ...profile, experience: items }; setP(n); return save(n); }}
        Form={ExperienceForm} />}
      {tab === 'education' && <Entries<Edu> title="التعليم والشهادات" max={20} items={profile.education} pending={pending}
        empty={{ institution: '', qualification: '', start: '', end: null }}
        describe={x => ({ title: x.qualification ?? '', sub: `${x.institution ?? ''} · ${date(x.start)} – ${x.end ? date(x.end) : 'حتى الآن'}` })}
        commit={items => { const n = { ...profile, education: items }; setP(n); return save(n); }}
        Form={EducationForm} />}
      {tab === 'skills' && <Skills p={profile} update={update} save={() => save()} pending={pending} />}
    </>
  );
}

function Basic({ p, update, save, pending }: { p: Profile; update: (x: Partial<Profile>) => void; save: () => void; pending: boolean }) {
  const [touched, setTouched] = useState(false);
  const nameError = touched && !(p.displayName ?? '').trim() ? 'الاسم مطلوب.' : undefined;
  const submit = (e: FormEvent) => { e.preventDefault(); setTouched(true); if ((p.displayName ?? '').trim()) save(); };
  return (
    <form className="form-card form" onSubmit={submit} noValidate>
      <div className="grid-2">
        <TextInput id="displayName" label="الاسم الكامل" required value={p.displayName ?? ''} maxLength={160} onChange={e => update({ displayName: e.target.value })} error={nameError} />
        <TextInput id="headline" label="المسمى المهني" value={p.headline ?? ''} maxLength={160} placeholder="مثال: محاسب أول" onChange={e => update({ headline: e.target.value })} />
      </div>
      <Select id="city" label="المدينة" value={p.city ?? ''} placeholder="اختر المدينة" options={[...cities.map(c => [c, c] as [string, string]), ...(p.city && !cities.includes(p.city as never) ? [[p.city, p.city] as [string, string]] : [])]}
        onChange={e => update({ city: e.target.value || null })} />
      <TextArea id="summary" label="نبذة مهنية" value={p.summary ?? ''} maxLength={4000} rows={6} placeholder="لخّص خبراتك وأهدافك المهنية" onChange={e => update({ summary: e.target.value })} />
      <div className="form-actions"><Submit pending={pending}>حفظ التغييرات</Submit></div>
    </form>
  );
}

type FormProps<T> = { value: T; onChange: (v: T) => void; errors: Record<string, string | undefined> };
function ExperienceForm({ value: x, onChange, errors }: FormProps<Exp>) {
  return (<>
    <div className="grid-2">
      <TextInput id="exp-title" label="المسمى الوظيفي" required value={x.title ?? ''} maxLength={160} onChange={e => onChange({ ...x, title: e.target.value })} error={errors.title} />
      <TextInput id="exp-employer" label="جهة العمل" required value={x.employer ?? ''} maxLength={160} onChange={e => onChange({ ...x, employer: e.target.value })} error={errors.employer} />
      <TextInput id="exp-start" label="تاريخ البداية" type="date" required max={today()} value={x.start} onChange={e => onChange({ ...x, start: e.target.value })} error={errors.start} />
      <TextInput id="exp-end" label="تاريخ النهاية" type="date" max={today()} value={x.end ?? ''} hint="اتركه فارغاً إن كنت ما تزال تعمل هنا" onChange={e => onChange({ ...x, end: e.target.value || null })} error={errors.end} />
    </div>
    <TextArea id="exp-desc" label="المهام والإنجازات" value={x.description ?? ''} maxLength={2000} rows={4} onChange={e => onChange({ ...x, description: e.target.value || null })} />
  </>);
}
function EducationForm({ value: x, onChange, errors }: FormProps<Edu>) {
  return (
    <div className="grid-2">
      <TextInput id="edu-q" label="المؤهل / التخصص" required value={x.qualification ?? ''} maxLength={160} onChange={e => onChange({ ...x, qualification: e.target.value })} error={errors.qualification} />
      <TextInput id="edu-i" label="الجامعة / المعهد" required value={x.institution ?? ''} maxLength={160} onChange={e => onChange({ ...x, institution: e.target.value })} error={errors.institution} />
      <TextInput id="edu-start" label="تاريخ البداية" type="date" required max={today()} value={x.start} onChange={e => onChange({ ...x, start: e.target.value })} error={errors.start} />
      <TextInput id="edu-end" label="تاريخ التخرج" type="date" max={today()} value={x.end ?? ''} hint="اتركه فارغاً إن لم تتخرج بعد" onChange={e => onChange({ ...x, end: e.target.value || null })} error={errors.end} />
    </div>
  );
}

function validateEntry(x: Record<string, unknown>): Record<string, string | undefined> {
  const e: Record<string, string | undefined> = {};
  for (const k of ['title', 'employer', 'qualification', 'institution']) if (k in x && !String(x[k] ?? '').trim()) e[k] = 'هذا الحقل مطلوب.';
  const start = String(x.start ?? ''); const end = x.end ? String(x.end) : '';
  if (!start) e.start = 'تاريخ البداية مطلوب.'; else if (start > today() || start < '1900-01-01') e.start = 'تاريخ غير صالح.';
  if (end && (end < start || end > today())) e.end = 'تاريخ النهاية يجب أن يكون بعد البداية وليس في المستقبل.';
  return e;
}

function Entries<T extends object>({ title, items, max, empty, describe, commit, Form, pending }: {
  title: string; items: T[]; max: number; empty: T; pending: boolean;
  describe: (x: T) => { title: string; sub: string; body?: string | null };
  commit: (items: T[]) => Promise<boolean>; Form: (p: FormProps<T>) => React.ReactNode;
}) {
  const [editing, setEditing] = useState<{ index: number; value: T } | null>(null);
  const [errors, setErrors] = useState<Record<string, string | undefined>>({});
  const [remove, setRemove] = useState<number | null>(null);
  async function submit(e: FormEvent) {
    e.preventDefault(); if (!editing) return;
    const v = validateEntry(editing.value as Record<string, unknown>); setErrors(v);
    if (Object.values(v).some(Boolean)) return;
    const clean = Object.fromEntries(Object.entries(editing.value).map(([k, val]) => [k, typeof val === 'string' ? (val.trim() || (k === 'end' || k === 'description' ? null : '')) : val])) as T;
    const next = editing.index < 0 ? [clean, ...items] : items.map((x, i) => (i === editing.index ? clean : x));
    if (await commit(next)) setEditing(null);
  }
  return (
    <section className="card">
      <div className="section-head"><h2 className="card-title">{title}</h2>
        <button className="btn small" disabled={items.length >= max || !!editing} onClick={() => { setErrors({}); setEditing({ index: -1, value: { ...empty } }); }}>+ إضافة</button></div>
      {items.length >= max && <p className="muted small">وصلت للحد الأقصى ({max}).</p>}
      {editing && (
        <form className="form card tight" onSubmit={submit} noValidate style={{ marginBottom: 16, borderColor: 'var(--accent)' }}>
          <Form value={editing.value} onChange={value => setEditing({ ...editing, value })} errors={errors} />
          <div className="form-actions"><Submit pending={pending}>حفظ</Submit><button type="button" className="btn ghost" onClick={() => setEditing(null)}>إلغاء</button></div>
        </form>
      )}
      {items.length === 0 && !editing ? <p className="muted">لم تضف أي عنصر بعد.</p> : (
        <div className="stack">{items.map((x, i) => { const d = describe(x); return (
          <div key={i} className="record">
            <div className="body"><h3>{d.title}</h3><div className="meta">{d.sub}</div>{d.body && <p className="pre small">{d.body}</p>}</div>
            <div className="row">
              <button className="btn ghost small" disabled={!!editing} onClick={() => { setErrors({}); setEditing({ index: i, value: { ...x } }); }}>تعديل</button>
              <button className="btn ghost small danger-text" disabled={!!editing} onClick={() => setRemove(i)}>حذف</button>
            </div>
          </div>); })}</div>
      )}
      <Confirm open={remove !== null} title="حذف هذا العنصر؟" confirmLabel="حذف" danger pending={pending}
        onCancel={() => setRemove(null)} onConfirm={async () => { if (await commit(items.filter((_, i) => i !== remove))) setRemove(null); }} />
    </section>
  );
}

function Skills({ p, update, save, pending }: { p: Profile; update: (x: Partial<Profile>) => void; save: () => void; pending: boolean }) {
  const [skill, setSkill] = useState('');
  const [skillError, setSkillError] = useState<string>();
  const pref = p.preferences ?? {};
  function add() {
    const s = skill.trim();
    if (!s) return;
    if (s.length > 80) { setSkillError('المهارة لا تتجاوز 80 حرفاً.'); return; }
    if (p.skills.some(x => x.toLowerCase() === s.toLowerCase())) { setSkillError('المهارة مضافة مسبقاً.'); return; }
    if (p.skills.length >= 50) { setSkillError('الحد الأقصى 50 مهارة.'); return; }
    update({ skills: [...p.skills, s] }); setSkill(''); setSkillError(undefined);
  }
  return (
    <form className="form-card form" onSubmit={e => { e.preventDefault(); save(); }} noValidate>
      <h2 className="card-title">المهارات</h2>
      <div className="row">
        <input className="input" style={{ flex: 1 }} aria-label="مهارة جديدة" placeholder="أضف مهارة ثم اضغط Enter" value={skill} maxLength={80}
          onChange={e => { setSkill(e.target.value); setSkillError(undefined); }} onKeyDown={e => { if (e.key === 'Enter') { e.preventDefault(); add(); } }} />
        <button type="button" className="btn ghost" onClick={add}>إضافة</button>
      </div>
      {skillError && <span className="small" style={{ color: 'var(--danger)' }}>{skillError}</span>}
      <div className="chips">{p.skills.map(s => (
        <span key={s} className="chip on">{s}<button type="button" className="chip-x" aria-label={`إزالة ${s}`} onClick={() => update({ skills: p.skills.filter(x => x !== s) })}>×</button></span>
      ))}{p.skills.length === 0 && <span className="muted small">لا توجد مهارات بعد.</span>}</div>
      <div className="divider" />
      <h2 className="card-title">تفضيلات العمل</h2>
      <div className="grid-2">
        <TextInput id="pref-title" label="المسمى المرغوب" value={pref.desiredTitle ?? ''} maxLength={160} onChange={e => update({ preferences: { ...pref, desiredTitle: e.target.value || null } })} />
        <Select id="pref-city" label="المدينة المفضلة" value={pref.desiredCity ?? ''} placeholder="أي مدينة" options={[...new Set([...cities, ...(pref.desiredCity ? [pref.desiredCity] : [])])].map(c => [c, c])} onChange={e => update({ preferences: { ...pref, desiredCity: e.target.value || null } })} />
        <Select id="pref-type" label="نوع الدوام" value={pref.employmentType ?? ''} placeholder="أي نوع" options={Object.entries(employmentTypes)}
          onChange={e => update({ preferences: { ...pref, employmentType: (e.target.value || null) as never } })} />
        <Select id="pref-mode" label="نمط العمل" value={pref.workMode ?? ''} placeholder="أي نمط" options={Object.entries(workModes)}
          onChange={e => update({ preferences: { ...pref, workMode: (e.target.value || null) as never, remote: e.target.value === 'Remote' } })} />
      </div>
      <div className="form-actions"><Submit pending={pending}>حفظ المهارات والتفضيلات</Submit></div>
    </form>
  );
}

export default function Page() { return <Suspense><ProfileEditor /></Suspense>; }
