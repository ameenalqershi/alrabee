'use client';
import { useEffect, useState } from 'react';
import { api, req, raw, newId, ApiError, type Schemas } from '@/lib/api/client';
import { errorText } from '@/lib/hooks';
import { usePublicSession } from '@/lib/session';
import { privacyStatus, dateTime } from '@/lib/format';
import { Alert, Confirm, PageHead, StatusBadge, useToast } from '@/components/ui';

const KEY = 'alrabee.erasure';

/** C23 — personal data export (JSON download) and account erasure request with status tracking. */
export default function Privacy() {
  const { session } = usePublicSession();
  const toast = useToast();
  const [exporting, setExporting] = useState(false);
  const [error, setError] = useState<string>();
  const [ask, setAsk] = useState(false);
  const [pending, setPending] = useState(false);
  const [receipt, setReceipt] = useState<Schemas['PrivacyReceipt'] | null>(null);
  const storageKey = session ? `${KEY}.${session.userId}` : null;

  useEffect(() => {
    if (!storageKey) return;
    const id = localStorage.getItem(storageKey);
    if (!id) return;
    req(() => api.GET('/api/v1/web/privacy/erasure-requests/{id}', { params: { path: { id } } }))
      .then(setReceipt).catch(e => { if (e instanceof ApiError && e.status === 404) localStorage.removeItem(storageKey); });
  }, [storageKey]);

  async function exportData() {
    setExporting(true); setError(undefined);
    try {
      const res = await raw('/api/v1/web/privacy/export');
      if (!res.ok) throw new ApiError(res.status);
      const url = URL.createObjectURL(await res.blob());
      const a = Object.assign(document.createElement('a'), { href: url, download: `alrabee-data-${new Date().toISOString().slice(0, 10)}.json` });
      document.body.append(a); a.click(); a.remove(); setTimeout(() => URL.revokeObjectURL(url), 10000);
      toast('تم تنزيل نسخة من بياناتك');
    } catch (e) { setError(errorText(e)); } finally { setExporting(false); }
  }

  async function requestErasure() {
    setPending(true); setError(undefined);
    const requestId = (storageKey && localStorage.getItem(`${storageKey}.pending`)) || newId();
    if (storageKey) localStorage.setItem(`${storageKey}.pending`, requestId);
    try {
      const r = await req(() => api.POST('/api/v1/web/privacy/erasure-requests', { body: { requestId } }));
      setReceipt(r); setAsk(false);
      if (storageKey) { localStorage.setItem(storageKey, r.id); localStorage.removeItem(`${storageKey}.pending`); }
      toast('تم إرسال طلب الحذف');
    } catch (e) { setError(errorText(e, { 409: 'لديك طلب حذف قائم بالفعل قيد المراجعة.' })); } finally { setPending(false); }
  }

  return (
    <>
      <PageHead title="الخصوصية وبياناتي" subtitle="تحكم في بياناتك الشخصية لدى الربيع." />
      {error && !ask && <Alert>{error}</Alert>}
      <div className="grid-2" style={{ alignItems: 'start' }}>
        <section className="card">
          <h2 className="card-title">تنزيل نسخة من بياناتك</h2>
          <p className="muted">ملف JSON يتضمن بيانات حسابك وملفك المهني وطلباتك. لا يتضمن محتوى السير الذاتية؛ يمكنك تنزيلها من صفحة السير.</p>
          <button className="btn ghost" onClick={exportData} disabled={exporting}>{exporting && <span className="spinner" />}تنزيل بياناتي</button>
        </section>
        <section className="card">
          <h2 className="card-title">حذف الحساب</h2>
          {receipt ? (
            <div className="stack">
              <div className="row"><span>حالة الطلب:</span><StatusBadge map={privacyStatus} value={receipt.status} /></div>
              <p className="muted small">أُرسل في {dateTime(receipt.createdAt)}. ستراجع الإدارة الطلب وتُعلمك بالنتيجة. بعد الموافقة تُحذف بياناتك الشخصية وتُحفظ السجلات المطلوبة نظاماً فقط.</p>
            </div>
          ) : (
            <>
              <p className="muted">يُراجع طلب الحذف من فريق الخصوصية. بعد الموافقة تُحذف بياناتك الشخصية وسيرك ويتعذر استعادة الحساب.</p>
              <button className="btn danger" onClick={() => setAsk(true)}>طلب حذف الحساب</button>
            </>
          )}
        </section>
      </div>
      <Confirm open={ask} title="طلب حذف الحساب؟" text="سيتم إرسال الطلب لفريق الخصوصية. لا يمكن التراجع بعد تنفيذ الحذف." confirmLabel="إرسال الطلب" danger
        pending={pending} error={error} onCancel={() => { setAsk(false); setError(undefined); }} onConfirm={requestErasure} />
    </>
  );
}
