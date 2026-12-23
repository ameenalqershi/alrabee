'use client';
import Link from 'next/link';
import { useRouter } from 'next/navigation';
import { useEffect, useMemo, useState, type FormEvent } from 'react';
import { api, req, newId } from '@/lib/api/client';
import { useAsync, errorText } from '@/lib/hooks';
import { emptyDetails, validateDetails } from '@/lib/staffing';
import { StaffingFields } from '@/components/staffing-form';
import { Alert, Empty, Failure, Loading, PageHead, Select, Submit } from '@/components/ui';

/** R02 — submit a staffing request. The Idempotency-Key is fixed per form so a retried submit cannot duplicate it. */
export default function NewRequest() {
  const router = useRouter();
  const orgs = useAsync(() => req(() => api.GET('/api/v1/web/employer/organizations')), []);
  const usable = useMemo(() => (orgs.data ?? []).filter(o => o.status !== 'Suspended'), [orgs.data]);
  const [org, setOrg] = useState('');
  const [d, setD] = useState(emptyDetails);
  const [errors, setErrors] = useState<ReturnType<typeof validateDetails>>({});
  const [error, setError] = useState<string>();
  const [pending, setPending] = useState(false);
  const key = useMemo(() => newId(), []);
  useEffect(() => { if (!org && usable.length) setOrg(usable[0].id); }, [usable, org]);

  if (orgs.loading) return <Loading />;
  if (orgs.error) return <Failure error={orgs.error} retry={orgs.reload} />;
  if (!usable.length) return <Empty icon="🏢" title="أضف جهة العمل أولاً" text="يجب تسجيل بيانات جهة عمل غير موقوفة قبل إرسال طلب احتياج." action={<Link className="btn" href="/employer/organization">إضافة جهة العمل</Link>} />;

  async function submit(e: FormEvent) {
    e.preventDefault();
    const v = validateDetails(d); setErrors(v);
    if (Object.values(v).some(Boolean)) return;
    setPending(true); setError(undefined);
    try {
      const r = await req(() => api.POST('/api/v1/web/employer/staffing-requests', { params: { header: { 'Idempotency-Key': key } },
        body: { organizationId: org, details: { ...d, title: d.title.trim(), city: d.city.trim(), requirements: d.requirements.trim() } } }));
      router.push(`/employer/requests/${r.id}/submitted`);
    } catch (err) { setError(errorText(err, { 409: 'وصلت جهة العمل للحد الأقصى من الطلبات المفتوحة، أو أُرسل هذا الطلب بتفاصيل مختلفة.', 403: 'جهة العمل موقوفة ولا يمكن الإرسال باسمها.' })); }
    finally { setPending(false); }
  }

  return (
    <div className="narrow" style={{ maxWidth: 820 }}>
      <PageHead title="طلب احتياج وظيفي جديد" subtitle="أخبر إدارة الربيع باحتياجك؛ الإدارة تعد الإعلان وتنشره." />
      <form className="form-card form" onSubmit={submit} noValidate>
        <Select id="org" label="اسم جهة العمل" required value={org} options={usable.map(o => [o.id, o.name])} onChange={e => setOrg(e.target.value)} />
        <StaffingFields value={d} onChange={setD} errors={errors} />
        {error && <Alert>{error}</Alert>}
        <div className="form-actions"><Submit pending={pending}>إرسال طلب الاحتياج</Submit><Link className="btn ghost" href="/employer/requests">إلغاء</Link></div>
      </form>
    </div>
  );
}
