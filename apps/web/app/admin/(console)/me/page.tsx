'use client';
import { useRouter } from 'next/navigation';
import { useStaffSession } from '@/lib/session';
import { dateTime, permissions } from '@/lib/format';
import { PageHead } from '@/components/ui';

/** Staff member's own session: grants and expiry (sessions are 15 minutes and cannot be refreshed). */
export default function Me() {
  const { session, signOut } = useStaffSession();
  const router = useRouter();
  if (!session) return null;
  return (
    <>
      <PageHead title="حسابي" subtitle={`تنتهي الجلسة ${dateTime(session.expiresAt)}`} actions={<button className="btn ghost" onClick={async () => { await signOut(); router.push('/admin/login'); }}>تسجيل الخروج</button>} />
      <section className="card">
        <h2 className="card-title">صلاحياتي ({session.permissions.length})</h2>
        <div className="chips">{session.permissions.map(p => <span key={p} className="chip on">{permissions[p]?.label ?? p}</span>)}</div>
        <p className="muted small mt-16">تُمنح الصلاحيات من مسؤول إدارة الموظفين، ويعيد الخادم التحقق منها مع كل عملية. لتغيير كلمة المرور أو جهاز المصادقة تواصل مع فريق التشغيل.</p>
      </section>
    </>
  );
}
