'use client';
import { useEffect, useMemo, useRef, useState, type FormEvent } from 'react';
import { api, req, newId, type Schemas } from '@/lib/api/client';
import { errorText } from '@/lib/hooks';
import { dateTime, senderRoles } from '@/lib/format';
import { Alert, Loading, Submit } from './ui';

type Msg = Schemas['StaffingMessage'];

/** R07 / A37 — conversation about one staffing request between the employer and AlRabee staff. */
export function MessageThread({ requestId, side, status }: { requestId: string; side: 'Employer' | 'Staff'; status: string }) {
  const [items, setItems] = useState<Msg[]>([]);
  const [loading, setLoading] = useState(true);
  const [loadError, setLoadError] = useState<string>();
  const [body, setBody] = useState('');
  const [pending, setPending] = useState(false);
  const [error, setError] = useState<string>();
  const end = useRef<HTMLDivElement>(null);
  const msgId = useRef(newId());
  const path = side === 'Staff' ? '/api/v1/staff/web/staffing-requests/{id}/messages' as const : '/api/v1/web/employer/staffing-requests/{id}/messages' as const;

  const load = useMemo(() => async () => {
    const all: Msg[] = []; let after: string | undefined;
    for (let i = 0; i < 10; i++) {
      const p = await req(() => api.GET(path, { params: { path: { id: requestId }, query: { after, limit: 50 } } }));
      all.push(...p.items); if (!p.next) break; after = p.next;
    }
    return all.sort((a, b) => +new Date(a.createdAt) - +new Date(b.createdAt));
  }, [path, requestId]);

  useEffect(() => {
    let live = true; setLoading(true); setLoadError(undefined);
    load().then(x => { if (live) { setItems(x); setLoading(false); } }, e => { if (live) { setLoadError(errorText(e)); setLoading(false); } });
    const t = setInterval(() => load().then(x => live && setItems(x)).catch(() => {}), 30000);
    return () => { live = false; clearInterval(t); };
  }, [load]);
  useEffect(() => { end.current?.scrollIntoView({ block: 'nearest' }); }, [items.length]);

  async function send(e: FormEvent) {
    e.preventDefault();
    const text = body.trim();
    if (!text) { setError('اكتب نص الرسالة.'); return; }
    setPending(true); setError(undefined);
    try {
      const m = await req(() => api.POST(path, { params: { path: { id: requestId } }, body: { id: msgId.current, body: text } }));
      setItems(x => [...x.filter(i => i.id !== m.id), m]); setBody(''); msgId.current = newId();
    } catch (err) { setError(errorText(err, { 409: 'لا يمكن إرسال رسائل على هذا الطلب في حالته الحالية.', 429: 'أرسلت رسائل كثيرة خلال وقت قصير. انتظر قليلاً.' })); }
    finally { setPending(false); }
  }

  return (
    <div className="stack">
      {loading ? <Loading rows={2} /> : loadError ? <Alert>{loadError}</Alert> : (
        <div className="thread" aria-live="polite">
          {items.length === 0 && <p className="muted">لا توجد رسائل بعد. {side === 'Employer' ? 'أرسل استفسارك إلى الإدارة، لا إلى المرشحين.' : ''}</p>}
          {items.map(m => (
            <div key={m.id} className={`bubble ${m.senderRole === side ? 'mine' : 'theirs'}`}>
              <div className="small bold">{m.senderRole === side ? 'أنت' : senderRoles[m.senderRole] ?? m.senderRole}</div>
              <div className="pre">{m.body}</div>
              <div className="muted small">{dateTime(m.createdAt)}</div>
            </div>
          ))}
          <div ref={end} />
        </div>
      )}
      {status === 'Rejected' || status === 'Cancelled' ? <p className="muted small">انتهى هذا الطلب، لذلك لا تُستقبل رسائل جديدة عليه.</p> : <form className="form" onSubmit={send} noValidate>
        <label className="sr-only" htmlFor={`msg-${requestId}`}>رسالة جديدة</label>
        <textarea id={`msg-${requestId}`} className="textarea" rows={3} maxLength={2000} placeholder="اكتب رسالتك…" value={body} onChange={e => setBody(e.target.value)}
          onKeyDown={e => { if (e.key === 'Enter' && (e.ctrlKey || e.metaKey)) send(e); }} />
        <div className="row" style={{ justifyContent: 'space-between' }}><span className="muted small">{body.length}/2000 · Ctrl+Enter للإرسال</span><Submit pending={pending}>إرسال رسالة</Submit></div>
        {error && <Alert>{error}</Alert>}
      </form>}
    </div>
  );
}
