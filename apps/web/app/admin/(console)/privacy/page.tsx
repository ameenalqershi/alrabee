'use client';
import { useState } from 'react';
import { api, req, type Schemas } from '@/lib/api/client';
import { useAsync, errorText } from '@/lib/hooks';
import { privacyStatus, dateTime } from '@/lib/format';
import { Confirm, Empty, Failure, Loading, PageHead, StatusBadge, useToast } from '@/components/ui';

type Item = Schemas['StaffPrivacyReceipt'];

/** A21 / A22 — erasure requests: approve (restricted erasure) or reject with a recorded reason. */
export default function PrivacyQueue() {
  const toast = useToast();
  const list = useAsync(() => req(() => api.GET('/api/v1/staff/web/privacy/erasure-requests')), []);
  const [act, setAct] = useState<{ i: Item; approve: boolean } | null>(null);
  const [pending, setPending] = useState(false);
  const [error, setError] = useState<string>();
  async function decide(reason: string) {
    if (!act) return;
    setPending(true); setError(undefined);
    try {
      const r = await req(() => api.POST('/api/v1/staff/web/privacy/erasure-requests/{id}/decision', { params: { path: { id: act.i.request.id } }, body: { revision: act.i.request.revision, approve: act.approve, reason } }));
      list.set((list.data ?? []).map(x => (x.request.id === r.id ? { ...x, request: r } : x))); setAct(null); toast(act.approve ? 'نُفّذ الحذف المقيّد' : 'رُفض الطلب');
    } catch (e) { setError(errorText(e, { 409: 'تغيّر الطلب منذ فتحه أو أن الحساب لديه التزامات قائمة.' })); } finally { setPending(false); }
  }
  return (
    <>
      <PageHead title="طلبات الخصوصية" subtitle="طلبات حذف الحسابات. الموافقة تحذف البيانات الشخصية والسير وتُبقي السجلات النظامية فقط." />
      {list.loading ? <Loading /> : list.error ? <Failure error={list.error} retry={list.reload} signInHref="/admin/login" /> : !list.data!.length ? <Empty icon="🔒" title="لا توجد طلبات خصوصية" /> : (
        <div className="table-wrap"><table className="table">
          <thead><tr><th>الطلب</th><th>المستخدم</th><th>التاريخ</th><th>الحالة</th><th><span className="sr-only">إجراءات</span></th></tr></thead>
          <tbody>{list.data!.map(i => (
            <tr key={i.request.id}><td className="ltr small">{i.request.id.slice(0, 8)}</td><td><a href={`/admin/users/${i.userId}`} className="ltr small">{i.userId.slice(0, 8)}</a></td>
              <td className="muted">{dateTime(i.request.createdAt)}</td><td><StatusBadge map={privacyStatus} value={i.request.status} /></td>
              <td className="row">{i.request.status === 'Pending' && <><button className="btn small danger" onClick={() => setAct({ i, approve: true })}>الموافقة والحذف</button><button className="btn ghost small" onClick={() => setAct({ i, approve: false })}>رفض</button></>}</td></tr>
          ))}</tbody>
        </table></div>
      )}
      <Confirm open={!!act} title={act?.approve ? 'تنفيذ الحذف المقيّد؟' : 'رفض طلب الحذف؟'} text={act?.approve ? 'لا يمكن التراجع: تُحذف البيانات الشخصية والسير وتُنهى الجلسات.' : 'سيبقى الحساب كما هو.'}
        reason confirmLabel={act?.approve ? 'تنفيذ الحذف' : 'رفض'} danger={act?.approve} pending={pending} error={error} onCancel={() => { setAct(null); setError(undefined); }} onConfirm={decide} />
    </>
  );
}
