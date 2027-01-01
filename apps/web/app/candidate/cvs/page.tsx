'use client';
import { useRef, useState } from 'react';
import { api, req, type Schemas } from '@/lib/api/client';
import { useAsync, errorText } from '@/lib/hooks';
import { checkPdf, downloadOwnCv, uploadCv, size } from '@/lib/cv';
import { cvStatus, date } from '@/lib/format';
import { Alert, Confirm, Empty, Failure, Loading, PageHead, StatusBadge, useToast } from '@/components/ui';

type Cv = Schemas['CvMetadata'];

/** C18 — CV library: upload, replace, download, security rescan and delete. */
export default function Cvs() {
  const toast = useToast();
  const list = useAsync(() => req(() => api.GET('/api/v1/web/candidate/cvs')), []);
  const input = useRef<HTMLInputElement>(null);
  const [target, setTarget] = useState<string | null>(null); // null = new upload, id = replace
  const [busy, setBusy] = useState<string>();
  const [error, setError] = useState<string>();
  const [remove, setRemove] = useState<Cv | null>(null);
  const [drag, setDrag] = useState(false);
  const items = list.data ?? [];
  const replace = (cvs: Cv[]) => list.set(cvs);

  function pick(replaceId: string | null) { setTarget(replaceId); input.current?.click(); }
  async function upload(file?: File) {
    if (!file) return;
    const problem = await checkPdf(file);
    if (problem) { setError(problem); return; }
    setBusy(target ?? 'new'); setError(undefined);
    try {
      const cv = await uploadCv(file, target ?? undefined);
      replace(target ? items.map(x => (x.id === target ? cv : x)) : [cv, ...items]);
      toast(cv.status === 'Clean' ? 'رُفعت السيرة وهي جاهزة للاستخدام' : cv.status === 'Rejected' ? 'رفض الفحص الأمني الملف' : 'رُفعت السيرة وهي قيد الفحص الأمني', cv.status === 'Rejected' ? 'error' : undefined);
    } catch (e) { setError(errorText(e, { 409: 'وصلت للحد الأقصى من السير المحفوظة أو أن الملف مستخدم في طلب قائم.' })); }
    finally { setBusy(undefined); setTarget(null); if (input.current) input.current.value = ''; }
  }
  async function rescan(cv: Cv) {
    setBusy(cv.id); setError(undefined);
    try { const u = await req(() => api.POST('/api/v1/web/candidate/cvs/{id}/rescan', { params: { path: { id: cv.id } } })); replace(items.map(x => (x.id === cv.id ? u : x))); toast(`الحالة الآن: ${cvStatus[u.status].text}`); }
    catch (e) { setError(errorText(e)); } finally { setBusy(undefined); }
  }
  async function download(cv: Cv) {
    setBusy(cv.id); setError(undefined);
    try { await downloadOwnCv(cv.id, cv.name); } catch (e) { setError(errorText(e, { 404: 'الملف غير متاح للتنزيل (قد يكون قيد الفحص أو مرفوضاً).' })); } finally { setBusy(undefined); }
  }
  async function del() {
    if (!remove) return;
    setBusy(remove.id); setError(undefined);
    try { await req(() => api.DELETE('/api/v1/web/candidate/cvs/{id}', { params: { path: { id: remove.id } } })); replace(items.filter(x => x.id !== remove.id)); setRemove(null); toast('حُذفت السيرة'); }
    catch (e) { setError(errorText(e, { 409: 'لا يمكن حذف سيرة مرتبطة بطلب توظيف قائم.' })); } finally { setBusy(undefined); }
  }

  return (
    <>
      <PageHead title="سيري الذاتية" subtitle="ملفات PDF حتى 5 ميجابايت. تُفحص كل سيرة أمنياً قبل استخدامها في التقديم." actions={<button className="btn" onClick={() => pick(null)} disabled={!!busy}>+ رفع سيرة</button>} />
      <input ref={input} type="file" accept="application/pdf,.pdf" hidden aria-label="اختيار ملف PDF" onChange={e => void upload(e.target.files?.[0])} />
      {error && <Alert>{error}</Alert>}
      <div className={`file-drop ${drag ? 'drag' : ''}`} role="button" tabIndex={0} style={{ marginBottom: 16 }}
        onClick={() => pick(null)} onKeyDown={e => { if (e.key === 'Enter' || e.key === ' ') { e.preventDefault(); pick(null); } }}
        onDragOver={e => { e.preventDefault(); setDrag(true); }} onDragLeave={() => setDrag(false)} onDrop={e => { e.preventDefault(); setDrag(false); setTarget(null); void upload(e.dataTransfer.files[0]); }}>
        {busy === 'new' ? <span><span className="spinner" /> جارٍ الرفع والفحص…</span> : <span><span className="bold">اسحب ملف PDF هنا</span> أو اضغط للاختيار</span>}
      </div>
      {list.loading ? <Loading /> : list.error ? <Failure error={list.error} retry={list.reload} /> : items.length === 0 ? (
        <Empty icon="📄" title="لا توجد سير ذاتية" text="ارفع سيرتك لتتمكن من التقديم على الوظائف." />
      ) : (
        <div className="stack">{items.map(cv => (
          <div key={cv.id} className="record">
            <div className="body"><h3 className="ltr" style={{ textAlign: 'start' }}>{cv.name}</h3><div className="meta">{size(cv.sizeBytes)} · رُفعت {date(cv.createdAt)}</div>
              <div className="tag"><StatusBadge map={cvStatus} value={cv.status} /></div></div>
            <div className="row">
              {busy === cv.id && <span className="spinner" aria-label="جارٍ التنفيذ" />}
              {cv.status === 'Clean' && <button className="btn ghost small" disabled={!!busy} onClick={() => download(cv)}>تنزيل</button>}
              {cv.status !== 'Clean' && <button className="btn ghost small" disabled={!!busy} onClick={() => rescan(cv)}>إعادة الفحص</button>}
              <button className="btn ghost small" disabled={!!busy} onClick={() => pick(cv.id)}>استبدال</button>
              <button className="btn ghost small danger-text" disabled={!!busy} onClick={() => setRemove(cv)}>حذف</button>
            </div>
          </div>
        ))}</div>
      )}
      <Confirm open={!!remove} title="حذف السيرة الذاتية؟" text={`سيُحذف الملف «${remove?.name ?? ''}» نهائياً.`} confirmLabel="حذف" danger pending={busy === remove?.id}
        onCancel={() => setRemove(null)} onConfirm={del} />
    </>
  );
}
