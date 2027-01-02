'use client';
import { useRef, useState } from 'react';
import { api, req, type Schemas } from '@/lib/api/client';
import { useAsync, errorText } from '@/lib/hooks';
import { checkPdf, uploadCv, size } from '@/lib/cv';
import { cvStatus, date } from '@/lib/format';
import { Alert, StatusBadge } from './ui';

/** Lists the candidate's CVs as radio options and offers an inline PDF upload (C18 / 1:159). */
export function CvPicker({ value, onChange }: { value: string; onChange: (id: string) => void }) {
  const cvs = useAsync(() => req(() => api.GET('/api/v1/web/candidate/cvs')), []);
  const [uploading, setUploading] = useState(false);
  const [error, setError] = useState<string>();
  const [drag, setDrag] = useState(false);
  const input = useRef<HTMLInputElement>(null);

  async function upload(file?: File) {
    if (!file) return;
    const problem = await checkPdf(file);
    if (problem) { setError(problem); return; }
    setUploading(true); setError(undefined);
    try {
      const cv = await uploadCv(file);
      cvs.set([cv, ...(cvs.data ?? [])]);
      if (cv.status === 'Clean') onChange(cv.id);
      else setError(cv.status === 'Rejected' ? 'رفض الفحص الأمني هذا الملف. ارفع نسخة أخرى سليمة.' : 'الملف قيد الفحص الأمني؛ يمكنك اختياره بعد اكتمال الفحص.');
    } catch (e) { setError(errorText(e, { 409: 'وصلت إلى الحد الأقصى لعدد السير المحفوظة. احذف سيرة قديمة أولاً.' })); }
    finally { setUploading(false); if (input.current) input.current.value = ''; }
  }

  const list: Schemas['CvMetadata'][] = cvs.data ?? [];
  return (
    <fieldset className="field" style={{ border: 0, padding: 0, margin: 0 }}>
      <legend className="label bold" style={{ marginBottom: 8 }}>السيرة الذاتية PDF <span style={{ color: 'var(--danger)' }}>*</span></legend>
      {cvs.loading && <div className="skeleton" style={{ height: 54 }} />}
      {list.map(cv => (
        <label key={cv.id} className="check card tight" style={{ alignItems: 'center', opacity: cv.status === 'Clean' ? 1 : 0.65 }}>
          <input type="radio" name="cv" value={cv.id} checked={value === cv.id} disabled={cv.status !== 'Clean'} onChange={() => onChange(cv.id)} />
          <span style={{ flex: 1 }}><span className="bold">{cv.name}</span><span className="muted small"> · {size(cv.sizeBytes)} · {date(cv.createdAt)}</span></span>
          <StatusBadge map={cvStatus} value={cv.status} />
        </label>
      ))}
      <div className={`file-drop ${drag ? 'drag' : ''}`} role="button" tabIndex={0}
        onClick={() => input.current?.click()} onKeyDown={e => { if (e.key === 'Enter' || e.key === ' ') { e.preventDefault(); input.current?.click(); } }}
        onDragOver={e => { e.preventDefault(); setDrag(true); }} onDragLeave={() => setDrag(false)}
        onDrop={e => { e.preventDefault(); setDrag(false); void upload(e.dataTransfer.files[0]); }}>
        {uploading ? <span><span className="spinner" /> جارٍ رفع الملف وفحصه…</span>
          : <span><span className="bold">ارفع سيرة جديدة</span><br /><span className="muted small">اسحب الملف هنا أو اضغط للاختيار — PDF حتى 5 ميجابايت</span></span>}
      </div>
      <input ref={input} type="file" accept="application/pdf,.pdf" hidden aria-label="رفع سيرة ذاتية PDF" onChange={e => void upload(e.target.files?.[0])} />
      {error && <Alert>{error}</Alert>}
    </fieldset>
  );
}
