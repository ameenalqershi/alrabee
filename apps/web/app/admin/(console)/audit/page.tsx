'use client';
import { useState, type FormEvent } from 'react';
import { api, req, type Schemas } from '@/lib/api/client';
import { usePaged } from '@/lib/hooks';
import { actionLabel, short } from '@/lib/admin';
import { dateTime, isUuid } from '@/lib/format';
import { Empty, Failure, LoadMore, Loading, PageHead } from '@/components/ui';

/** A17 / A18 — append-only audit trail with target / action filters. Reading the trail is itself audited. */
export default function Audit() {
  const [draft, setDraft] = useState({ target: '', action: '' });
  const [f, setF] = useState(draft);
  const [err, setErr] = useState<string>();
  const [open, setOpen] = useState<string | null>(null);
  const page = usePaged<Schemas['AuditItem'], Schemas['AuditCursor']>(c => req(() => api.GET('/api/v1/staff/web/operations/audit', { params: { query: {
    target: f.target || undefined, action: f.action || undefined, before: c?.occurredAt, beforeId: c?.id, limit: 50 } } })) as never, [f.target, f.action]);
  function submit(e: FormEvent) {
    e.preventDefault();
    if (draft.target && !isUuid(draft.target.trim())) { setErr('معرّف الهدف يجب أن يكون UUID كاملاً.'); return; }
    setErr(undefined); setF({ target: draft.target.trim(), action: draft.action.trim() });
  }
  return (
    <>
      <PageHead title="سجل التدقيق" subtitle="سجل غير قابل للتعديل لكل عمليات الإدارة الحساسة." />
      <form className="card tight row" onSubmit={submit} style={{ marginBottom: 16 }}>
        <input className="input ltr" style={{ flex: 2, minWidth: 220 }} placeholder="معرّف الهدف (UUID)" aria-label="معرّف الهدف" value={draft.target} onChange={e => setDraft({ ...draft, target: e.target.value })} />
        <input className="input ltr" style={{ flex: 1, minWidth: 160 }} placeholder="الإجراء، مثل Job.Publish" aria-label="الإجراء" maxLength={80} value={draft.action} onChange={e => setDraft({ ...draft, action: e.target.value })} />
        <button className="btn">تصفية</button>
        {(f.target || f.action) && <button type="button" className="btn ghost" onClick={() => { setDraft({ target: '', action: '' }); setF({ target: '', action: '' }); }}>مسح</button>}
      </form>
      {err && <p className="small" style={{ color: 'var(--danger)' }}>{err}</p>}
      {page.loading ? <Loading /> : page.error ? <Failure error={page.error} retry={page.reload} signInHref="/admin/login" /> : !page.items.length ? <Empty icon="🗂" title="لا توجد أحداث مطابقة" /> : (
        <>
          <div className="table-wrap"><table className="table">
            <thead><tr><th>الوقت</th><th>الإجراء</th><th>المنفّذ</th><th>الهدف</th></tr></thead>
            <tbody>{page.items.map(a => (
              <tr key={a.id} className="clickable" onClick={() => setOpen(open === a.id ? null : a.id)}>
                <td className="muted">{dateTime(a.occurredAt)}</td><td className="bold">{actionLabel(a.action)}</td>
                <td className="ltr small">{open === a.id ? a.actorUserId : short(a.actorUserId)}</td>
                <td className="ltr small">{a.targetId ? (open === a.id ? a.targetId : short(a.targetId)) : '—'}{open === a.id && a.organizationId && <div className="muted">org {a.organizationId}</div>}</td>
              </tr>
            ))}</tbody>
          </table></div>
          <LoadMore hasMore={page.hasMore} loading={page.loadingMore} onClick={page.loadMore} count={page.items.length} noun="حدث" />
        </>
      )}
    </>
  );
}
