'use client';
import type { StaffingDetails } from '@/lib/staffing';
import { cities, employmentTypes, workModes } from '@/lib/format';
import { Select, TextArea, TextInput } from './ui';

/** Shared fields of R02 (new request) and R04 (clarification). */
export function StaffingFields({ value: d, onChange, errors }: { value: StaffingDetails; onChange: (d: StaffingDetails) => void; errors: Partial<Record<keyof StaffingDetails, string>> }) {
  return (
    <>
      <div className="grid-2">
        <TextInput id="title" label="المسمى المطلوب" required value={d.title} maxLength={200} placeholder="مثال: مطوّر برمجيات" onChange={e => onChange({ ...d, title: e.target.value })} error={errors.title} />
        <TextInput id="headcount" label="العدد المطلوب" required type="number" min={1} max={1000} value={Number.isNaN(d.headcount) ? '' : d.headcount}
          onChange={e => onChange({ ...d, headcount: e.target.valueAsNumber })} error={errors.headcount} />
        <Select id="city" label="المدينة" required value={d.city} placeholder="اختر المدينة" options={[...cities.map(c => [c, c] as [string, string]), ...(d.city && !cities.includes(d.city as never) ? [[d.city, d.city] as [string, string]] : [])]}
          onChange={e => onChange({ ...d, city: e.target.value })} error={errors.city} />
        <Select id="employmentType" label="نوع الدوام" required value={d.employmentType} options={Object.entries(employmentTypes)} onChange={e => onChange({ ...d, employmentType: e.target.value as never })} />
        <Select id="workMode" label="نمط العمل" value={d.workMode ?? ''} placeholder="غير محدد" options={Object.entries(workModes)} onChange={e => onChange({ ...d, workMode: (e.target.value || null) as never })} />
      </div>
      <TextArea id="requirements" label="المتطلبات والملاحظات" required value={d.requirements} maxLength={16000} rows={8}
        placeholder="المهام، الخبرة المطلوبة، المؤهلات، ساعات العمل، الراتب التقريبي إن وجد…" onChange={e => onChange({ ...d, requirements: e.target.value })} error={errors.requirements} />
    </>
  );
}
