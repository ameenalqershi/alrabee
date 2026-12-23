'use client';
import type { Schemas } from '@/lib/api/client';
import { categories, cities, employmentTypes, workModes } from '@/lib/format';
import { Select, TextArea, TextInput } from './ui';

export type JobDetails = Schemas['JobDetailsInput'];
export function validateJob(d: JobDetails): Partial<Record<keyof JobDetails, string>> {
  const exp = d.expiresAt ? new Date(d.expiresAt) : null;
  return {
    title: d.title.trim() ? undefined : 'عنوان الإعلان مطلوب.',
    description: d.description.trim().length < 30 ? 'اكتب وصفاً لا يقل عن 30 حرفاً.' : undefined,
    city: d.city.trim() ? undefined : 'المدينة مطلوبة.',
    expiresAt: exp && exp <= new Date() ? 'تاريخ الانتهاء يجب أن يكون في المستقبل.' : undefined,
    minimumExperienceYears: d.minimumExperienceYears != null && (d.minimumExperienceYears < 0 || d.minimumExperienceYears > 50 || !Number.isInteger(d.minimumExperienceYears)) ? 'بين 0 و50 سنة.' : undefined,
  };
}

/** A10 / A31 — advertisement fields prepared by staff. */
export function JobFields({ value: d, onChange, errors }: { value: JobDetails; onChange: (d: JobDetails) => void; errors: Partial<Record<keyof JobDetails, string>> }) {
  const local = d.expiresAt ? new Date(new Date(d.expiresAt).getTime() - new Date().getTimezoneOffset() * 60000).toISOString().slice(0, 10) : '';
  return (
    <>
      <TextInput id="job-title" label="عنوان الإعلان" required value={d.title} maxLength={200} onChange={e => onChange({ ...d, title: e.target.value })} error={errors.title} />
      <div className="grid-2">
        <Select id="job-city" label="المدينة" required value={d.city} placeholder="اختر المدينة" options={[...cities.map(c => [c, c] as [string, string]), ...(d.city && !cities.includes(d.city as never) ? [[d.city, d.city] as [string, string]] : [])]} onChange={e => onChange({ ...d, city: e.target.value })} error={errors.city} />
        <Select id="job-type" label="نوع الدوام" required value={d.employmentType} options={Object.entries(employmentTypes)} onChange={e => onChange({ ...d, employmentType: e.target.value as never })} />
        <Select id="job-mode" label="نمط العمل" value={d.workMode ?? ''} placeholder="غير محدد" options={Object.entries(workModes)} onChange={e => onChange({ ...d, workMode: (e.target.value || null) as never })} />
        <Select id="job-cat" label="التصنيف" value={d.category ?? ''} placeholder="بدون تصنيف" options={[...categories.map(c => [c, c] as [string, string]), ...(d.category && !categories.includes(d.category as never) ? [[d.category, d.category] as [string, string]] : [])]} onChange={e => onChange({ ...d, category: e.target.value || null })} />
        <TextInput id="job-exp" label="الحد الأدنى لسنوات الخبرة" type="number" min={0} max={50} value={d.minimumExperienceYears ?? ''} onChange={e => onChange({ ...d, minimumExperienceYears: e.target.value === '' ? null : e.target.valueAsNumber })} error={errors.minimumExperienceYears} />
        <TextInput id="job-exp-date" label="ينتهي الإعلان في" type="date" value={local} hint="اختياري؛ يُغلق الإعلان تلقائياً بعده" min={new Date().toISOString().slice(0, 10)}
          onChange={e => onChange({ ...d, expiresAt: e.target.value ? new Date(`${e.target.value}T23:59:00`).toISOString() : null })} error={errors.expiresAt} />
      </div>
      <TextArea id="job-desc" label="الوصف والمتطلبات" required value={d.description} maxLength={16000} rows={12} onChange={e => onChange({ ...d, description: e.target.value })} error={errors.description}
        hint="نص عادي. لا تذكر اسم جهة العمل؛ تُنشر الإعلانات باسم الربيع." />
    </>
  );
}
