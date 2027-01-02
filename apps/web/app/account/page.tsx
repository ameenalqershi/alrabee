'use client';
import Link from 'next/link';
import { useRouter } from 'next/navigation';
import { useState } from 'react';
import { api, req } from '@/lib/api/client';
import { useAsync, errorText } from '@/lib/hooks';
import { usePublicSession } from '@/lib/session';
import { accountKinds, dateTime } from '@/lib/format';
import { Alert, Confirm, Failure, Loading, PageHead, useToast } from '@/components/ui';

/** S04 / C24 — account security: active sessions, revoke one, sign out everywhere, password reset. */
export default function Security() {
  const { session, signOut } = usePublicSession();
  const router = useRouter();
  const toast = useToast();
  const sessions = useAsync(() => req(() => api.GET('/api/v1/web/sessions/')), []);
  const [revoke, setRevoke] = useState<string | 'all' | null>(null);
  const [pending, setPending] = useState(false);
  const [error, setError] = useState<string>();

  async function confirm() {
    setPending(true); setError(undefined);
    try {
      if (revoke === 'all') {
        await req(() => api.POST('/api/v1/web/sessions/logout-all'));
        await signOut(); router.push('/login'); return;
      }
      await req(() => api.DELETE('/api/v1/web/sessions/{sessionId}', { params: { path: { sessionId: revoke! } } }));
      if (revoke === session?.sessionId) { await signOut(); router.push('/login'); return; }
      sessions.set((sessions.data ?? []).filter(s => s.sessionId !== revoke)); setRevoke(null); toast('تم إنهاء الجلسة');
    } catch (e) { setError(errorText(e)); } finally { setPending(false); }
  }

  return (
    <>
      <PageHead title="الأمان والجلسات" subtitle={session ? `نوع الحساب: ${accountKinds[session.accountKind]}` : undefined} />
      <section className="card" style={{ marginBottom: 16 }}>
        <h2 className="card-title">كلمة المرور</h2>
        <p className="muted">لتغيير كلمة المرور اطلب رمز استعادة إلى بريدك ثم عيّن كلمة جديدة. سيتم إنهاء جميع الجلسات بعد التغيير.</p>
        <Link className="btn ghost" href="/forgot-password">تغيير كلمة المرور</Link>
      </section>
      <section className="card">
        <div className="section-head"><h2 className="card-title">الجلسات النشطة</h2>
          <button className="btn ghost small danger-text" onClick={() => setRevoke('all')}>تسجيل الخروج من كل الأجهزة</button></div>
        {sessions.loading ? <Loading rows={2} /> : sessions.error ? <Failure error={sessions.error} retry={sessions.reload} /> : (
          <div className="table-wrap"><table className="table">
            <thead><tr><th>الجلسة</th><th>تنتهي في</th><th><span className="sr-only">إجراء</span></th></tr></thead>
            <tbody>{(sessions.data ?? []).map(s => (
              <tr key={s.sessionId}>
                <td><span className="ltr">{s.sessionId.slice(0, 8)}</span>{s.sessionId === session?.sessionId && <span className="badge ok" style={{ marginInlineStart: 8 }}>هذا الجهاز</span>}</td>
                <td>{dateTime(s.expiresAt)}</td>
                <td><button className="btn ghost small" onClick={() => setRevoke(s.sessionId)}>إنهاء</button></td>
              </tr>
            ))}</tbody>
          </table></div>
        )}
      </section>
      {error && !revoke && <Alert>{error}</Alert>}
      <Confirm open={!!revoke} title={revoke === 'all' ? 'تسجيل الخروج من كل الأجهزة؟' : 'إنهاء هذه الجلسة؟'}
        text={revoke === 'all' || revoke === session?.sessionId ? 'سيتم تسجيل خروجك من هذا الجهاز أيضاً.' : 'سيُطلب من ذلك الجهاز تسجيل الدخول من جديد.'}
        confirmLabel="تأكيد" danger pending={pending} error={error} onCancel={() => { setRevoke(null); setError(undefined); }} onConfirm={confirm} />
    </>
  );
}
