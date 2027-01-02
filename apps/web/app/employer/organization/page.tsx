'use client';
import { useState, type FormEvent } from 'react';
import { api, req, ApiError, type Schemas } from '@/lib/api/client';
import { useAsync, errorText } from '@/lib/hooks';
import { cities, organizationStatus, date, normalizePhone, phoneHint, phoneOk } from '@/lib/format';
import { emailOk } from '@/components/auth';
import { Alert, Empty, Failure, Loading, PageHead, Select, StatusBadge, Submit, TextArea, TextInput, useToast } from '@/components/ui';

type Org = Schemas['OrganizationSnapshot'];
type Form = { name: string; contactEmail: string; contactPhone: string; city: string; website: string; sector: string; summary: string; publicListing: boolean };
const blank: Form = { name: '', contactEmail: '', contactPhone: '', city: '', website: '', sector: '', summary: '', publicListing: false };
const toForm = (o: Org): Form => ({ name: o.name, contactEmail: o.contactEmail ?? '', contactPhone: o.contactPhone ?? '', city: o.city ?? '', website: o.website ?? '', sector: o.sector ?? '', summary: o.summary ?? '', publicListing: !!o.publicListing });

function validate(f: Form): Partial<Record<keyof Form, string>> {
  let site: string | undefined;
  if (f.website.trim()) { try { const u = new URL(f.website.trim()); if (u.protocol !== 'https:') site = 'يجب أن يبدأ الرابط بـ https://'; } catch { site = 'أدخل رابطاً صحيحاً يبدأ بـ https://'; } }
  return {
    name: f.name.trim() ? undefined : 'اسم جهة العمل مطلوب.',
    contactEmail: emailOk(f.contactEmail) ? undefined : 'أدخل بريداً مهنياً صحيحاً.',
    contactPhone: phoneOk(f.contactPhone) ? undefined : phoneHint,
    city: f.city.trim() ? undefined : 'المدينة مطلوبة.',
    website: site,
  };
}

/** R08 / R10 — organizations the employer owns: create, edit contact data and opt in to the public company directory. */
export default function Organization() {
  const toast = useToast();
  const orgs = useAsync(() => req(() => api.GET('/api/v1/web/employer/organizations')), []);
  const [editing, setEditing] = useState<{ id: string | null; f: Form; version?: number } | null>(null);
  const [errors, setErrors] = useState<ReturnType<typeof validate>>({});
  const [error, setError] = useState<string>();
  const [pending, setPending] = useState(false);
  const list = orgs.data ?? [];
  const current = editing ?? (orgs.data && list.length === 0 ? { id: null, f: blank } : null);

  async function submit(e: FormEvent) {
    e.preventDefault(); if (!current) return;
    const f = current.f; const v = validate(f); setErrors(v);
    if (Object.values(v).some(Boolean)) return;
    setPending(true); setError(undefined);
    const body = { name: f.name.trim(), contactEmail: f.contactEmail.trim(), contactPhone: normalizePhone(f.contactPhone), city: f.city.trim(),
      website: f.website.trim() || null, sector: f.sector.trim() || null, summary: f.summary.trim() || null, publicListing: f.publicListing };
    try {
      const saved = current.id
        ? await req(() => api.PUT('/api/v1/web/employer/organizations/{id}', { params: { path: { id: current.id! } }, body: { ...body, version: current.version! } }))
        : await req(() => api.POST('/api/v1/web/employer/organizations', { body }));
      orgs.set(current.id ? list.map(o => (o.id === saved.id ? saved : o)) : [...list, saved]);
      setEditing(null);
      toast(current.id ? (saved.version === current.version ? 'لم يتغير شيء' : saved.status === 'Pending' ? 'حُفظت البيانات وستُراجع من الإدارة' : 'تم حفظ البيانات') : 'أُضيفت جهة العمل وهي قيد التحقق');
    } catch (err) {
      setError(err instanceof ApiError && err.status === 409 ? (current.id ? 'عُدّلت البيانات من مكان آخر. حدّث الصفحة.' : 'وصلت للحد الأقصى من جهات العمل.') : errorText(err));
    } finally { setPending(false); }
  }

  if (orgs.loading) return <Loading />;
  if (orgs.error) return <Failure error={orgs.error} retry={orgs.reload} />;
  const set = (patch: Partial<Form>) => current && setEditing({ ...current, f: { ...current.f, ...patch } });

  return (
    <>
      <PageHead title="بيانات جهة العمل" subtitle="بيانات التواصل الخاصة بطلبات الاحتياج. أي تعديل عليها يعيد التحقق من الإدارة."
        actions={!current && list.length < 10 && <button className="btn ghost" onClick={() => { setErrors({}); setEditing({ id: null, f: blank }); }}>+ جهة عمل أخرى</button>} />
      {current && (
        <form className="form-card form" onSubmit={submit} noValidate style={{ marginBottom: 20 }}>
          <h2 className="card-title">{current.id ? 'تعديل بيانات جهة العمل' : 'تسجيل جهة عمل'}</h2>
          {current.id && list.find(o => o.id === current.id)?.status === 'Verified' && <Alert tone="warn">جهتك موثقة الآن. حفظ أي تعديل يعيدها إلى التحقق، وتختفي إعلاناتها المنشورة وملفها العام حتى توثقها الإدارة من جديد.</Alert>}
          <div className="grid-2">
            <TextInput id="org-name" label="اسم جهة العمل" required value={current.f.name} maxLength={200} onChange={e => set({ name: e.target.value })} error={errors.name} />
            <TextInput id="org-sector" label="القطاع" value={current.f.sector} maxLength={80} placeholder="مثال: تقنية المعلومات" onChange={e => set({ sector: e.target.value })} />
            <TextInput id="org-email" label="البريد المهني" type="email" className="input ltr" required value={current.f.contactEmail} maxLength={254} onChange={e => set({ contactEmail: e.target.value })} error={errors.contactEmail} />
            <TextInput id="org-phone" label="رقم الهاتف" type="tel" className="input ltr" required value={current.f.contactPhone} maxLength={20} placeholder="+967..." onChange={e => set({ contactPhone: e.target.value })} error={errors.contactPhone} />
            <Select id="org-city" label="المدينة" required value={current.f.city} placeholder="اختر المدينة" options={[...cities.map(c => [c, c] as [string, string]), ...(current.f.city && !cities.includes(current.f.city as never) ? [[current.f.city, current.f.city] as [string, string]] : [])]} onChange={e => set({ city: e.target.value })} error={errors.city} />
            <TextInput id="org-site" label="الموقع الإلكتروني (اختياري)" type="url" className="input ltr" value={current.f.website} maxLength={500} placeholder="https://" onChange={e => set({ website: e.target.value })} error={errors.website} />
          </div>
          <TextArea id="org-summary" label="نبذة عن الجهة (اختياري)" value={current.f.summary} maxLength={600} rows={4} onChange={e => set({ summary: e.target.value })} />
          <label className="switch-row card tight">
            <span><span className="bold" id="listing-label">إظهار الجهة في دليل الشركات العام</span><br /><span className="muted small" id="listing-hint">يظهر الاسم والقطاع والمدينة والنبذة والإعلانات المفتوحة للزوار بعد توثيق الجهة. بدونه تبقى إعلاناتك «سرية».</span></span>
            <input type="checkbox" role="switch" className="switch" aria-labelledby="listing-label" aria-describedby="listing-hint" checked={current.f.publicListing} onChange={e => set({ publicListing: e.target.checked })} />
          </label>
          {error && <Alert>{error}</Alert>}
          <div className="form-actions"><Submit pending={pending}>{current.id ? 'حفظ بيانات التواصل' : 'تسجيل جهة العمل'}</Submit>
            {list.length > 0 && <button type="button" className="btn ghost" onClick={() => { setEditing(null); setError(undefined); }}>إلغاء</button>}</div>
        </form>
      )}
      {list.length === 0 && !current ? <Empty icon="🏢" title="لا توجد جهة عمل" /> : (
        <div className="stack">{list.map(o => (
          <div key={o.id} className="record">
            <div className="body"><h3>{o.name}</h3>
              <div className="meta">{[o.sector, o.city, o.contactEmail, o.contactPhone].filter(Boolean).join(' · ')} · أُضيفت {date(o.createdAt)}</div>
              <div className="tag row"><StatusBadge map={organizationStatus} value={o.status} />{o.publicListing && <span className="badge info">{o.status === 'Verified' ? 'ظاهرة في الدليل' : o.status === 'Pending' ? 'ستظهر في الدليل بعد التوثيق' : 'مخفية من الدليل'}</span>}</div></div>
            <div className="row"><button className="btn ghost small" disabled={!!editing} onClick={() => { setErrors({}); setEditing({ id: o.id, f: toForm(o), version: o.version }); }}>تعديل</button></div>
          </div>
        ))}</div>
      )}
    </>
  );
}
