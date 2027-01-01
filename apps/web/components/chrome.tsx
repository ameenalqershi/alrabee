'use client';
import Link from 'next/link';
import { usePathname, useRouter } from 'next/navigation';
import { useEffect, useState, type ReactNode } from 'react';
import { usePublicSession, useStaffSession, canAny, canSeeTotals } from '@/lib/session';
import { api, req } from '@/lib/api/client';
import { Empty, Loading } from './ui';
import { allStaffing, seenKey } from '@/lib/staffing';

export function Brand({ href = '/' }: { href?: string }) {
  return (
    <Link href={href} className="brand" aria-label="الربيع — الصفحة الرئيسية">
      <span className="words"><span className="ar">الربيع</span><span className="en">ALRABEE</span></span>
      {/* eslint-disable-next-line @next/next/no-img-element */}
      <img src="/logo-mark.svg" alt="" width={44} height={44} />
    </Link>
  );
}

const isActive = (path: string, href: string, exact = false) => (exact ? path === href : path === href || path.startsWith(href + '/'));

/** Public top header (design 1:16): brand, primary navigation, sign-in and the employer call to action. */
export function PublicHeader() {
  const path = usePathname();
  const { session, ready } = usePublicSession();
  const [open, setOpen] = useState(false);
  useEffect(() => setOpen(false), [path]);
  const home = session?.accountKind === 'Employer' ? '/employer' : '/candidate';
  const nav: [string, string, boolean?][] = [['/', 'الرئيسية', true], ['/jobs', 'الوظائف'], ['/companies', 'الشركات'], ['/about', 'من نحن']];
  return (
    <header className="site-header">
      <div className="inner">
        <Brand />
        <nav className={`main-nav ${open ? 'open' : ''}`} aria-label="التنقل الرئيسي" id="main-nav">
          {nav.map(([href, label, exact]) => <Link key={href} href={href} aria-current={isActive(path, href, exact) ? 'page' : undefined}>{label}</Link>)}
        </nav>
        <div className="header-actions">
          <button className="menu-toggle" aria-expanded={open} aria-controls="main-nav" onClick={() => setOpen(o => !o)}>القائمة</button>
          {ready && (session
            ? <Link href={home} className="bold">حسابي</Link>
            : <Link href={/^\/(login|register|confirm-email|forgot-password|reset-password|session-expired)?$/.test(path) ? '/login' : `/login?next=${encodeURIComponent(path)}`} className="bold">تسجيل الدخول</Link>)}
          {session?.accountKind !== 'Candidate' && (
            <Link href={session?.accountKind === 'Employer' ? '/employer/requests/new' : '/register?kind=Employer'} className="btn hide-sm">أرسل احتياجك الوظيفي</Link>
          )}
        </div>
      </div>
    </header>
  );
}

export function PublicFooter() {
  return (
    <footer style={{ borderTop: '1px solid var(--line)', background: 'var(--paper)' }}>
      <div className="container row" style={{ paddingBlock: 28 }}>
        <span className="muted small">© {new Date().getFullYear()} الربيع — منصة وساطة توظيف مركزية</span>
        <span className="spacer" />
        <Link href="/help" className="small">مركز المساعدة</Link>
        <Link href="/terms" className="small">الشروط وسياسة الخصوصية</Link>
        <Link href="/admin/login" className="small muted">دخول الإدارة</Link>
      </div>
    </footer>
  );
}

export type NavItem = { href: string; label: string; exact?: boolean; badge?: number; show?: boolean };

/** Sidebar application shell used by candidate, employer and administration areas (design 14:177, 21:871, 14:2537). */
export function Shell({ title, crumb, nav, onSignOut, children, home = '/', account = '/account' }: { title: string; crumb: string; nav: NavItem[]; onSignOut: () => void; children: ReactNode; home?: string; account?: string }) {
  const path = usePathname();
  return (
    <>
      <header className="site-header">
        <div className="inner">
          <Brand href={home} />
          <span className="header-crumb">{crumb} / الربيع</span>
          <div className="header-actions"><Link href={account} className="muted">حسابي</Link></div>
        </div>
      </header>
      <div className="shell">
        <main id="main">{children}</main>
        <aside aria-label={title}>
          <div className="side-title">{title}</div>
          <nav className="side-nav">
            {nav.filter(n => n.show !== false).map(n => (
              <Link key={n.href} href={n.href} aria-current={isActive(path, n.href, n.exact) ? 'page' : undefined}>
                <span>{n.label}</span>{!!n.badge && <span className="count-pill">{n.badge}</span>}
              </Link>
            ))}
          </nav>
          <div className="side-foot side-nav"><button onClick={onSignOut}>تسجيل الخروج</button></div>
        </aside>
      </div>
    </>
  );
}

/** Guards a public account area: waits for the session, sends visitors to sign-in and blocks the wrong account kind. */
export function RequireAccount({ kind, children }: { kind: 'Candidate' | 'Employer'; children: ReactNode }) {
  const { session, ready } = usePublicSession();
  const router = useRouter();
  const path = usePathname();
  useEffect(() => { if (ready && !session) router.replace(`/login?next=${encodeURIComponent(path)}`); }, [ready, session, router, path]);
  if (!ready || !session) return <div className="container"><Loading /></div>;
  if (session.accountKind !== kind) {
    return (
      <div className="container">
        <Empty icon="⛔" title="لا تملك صلاحية الوصول"
          text={kind === 'Employer' ? 'هذه الصفحة مخصصة لحسابات أصحاب العمل.' : 'هذه الصفحة مخصصة لحسابات الباحثين عن عمل.'}
          action={<Link className="btn" href={session.accountKind === 'Employer' ? '/employer' : '/candidate'}>الانتقال إلى حسابي</Link>} />
      </div>
    );
  }
  return <>{children}</>;
}

export function CandidateShell({ children }: { children: ReactNode }) {
  const { signOut } = usePublicSession();
  const router = useRouter();
  const [unread, setUnread] = useState(0);
  const path = usePathname();
  useEffect(() => {
    req(() => api.GET('/api/v1/web/notifications', { params: { query: { unreadOnly: true, limit: 1 } } }))
      .then(p => setUnread(p.unreadCount ?? 0)).catch(() => {});
  }, [path]);
  return (
    <RequireAccount kind="Candidate">
      <Shell title="الباحث عن عمل" crumb="الباحث عن عمل" home="/candidate" onSignOut={async () => { await signOut(); router.push('/'); }} nav={[
        { href: '/candidate', label: 'الرئيسية', exact: true },
        { href: '/jobs', label: 'الوظائف' },
        { href: '/companies', label: 'الشركات' },
        { href: '/candidate/applications', label: 'طلباتي' },
        { href: '/candidate/interviews', label: 'المقابلات' },
        { href: '/candidate/saved', label: 'المحفوظة' },
        { href: '/candidate/profile', label: 'ملفي المهني' },
        { href: '/candidate/cvs', label: 'سيري الذاتية' },
        { href: '/candidate/notifications', label: 'الإشعارات', badge: unread },
        { href: '/account', label: 'الإعدادات' },
      ]}>{children}</Shell>
    </RequireAccount>
  );
}

export function EmployerShell({ children }: { children: ReactNode }) {
  const { signOut } = usePublicSession();
  const router = useRouter();
  const [unread, setUnread] = useState(0);
  const path = usePathname();
  const { session } = usePublicSession();
  useEffect(() => {
    if (session?.accountKind !== 'Employer') return;
    // Employer alerts: request state changes since the notifications page was last opened, plus unread replies from staff.
    const seen = Number(localStorage.getItem(seenKey(session.userId)) ?? 0);
    Promise.all([
      allStaffing(false, undefined, 2),
      req(() => api.GET('/api/v1/web/notifications', { params: { query: { unreadOnly: true, limit: 1 } } })),
    ]).then(([rows, inbox]) => setUnread(rows.filter(r => +new Date(r.updatedAt) > seen).length + (inbox.unreadCount ?? 0))).catch(() => {});
  }, [path, session]);
  return (
    <RequireAccount kind="Employer">
      <Shell title="طلبات أصحاب العمل" crumb="طلبات أصحاب العمل" home="/employer" onSignOut={async () => { await signOut(); router.push('/'); }} nav={[
        { href: '/employer', label: 'لوحة الجهة', exact: true },
        { href: '/employer/requests', label: 'طلباتي', exact: true },
        { href: '/employer/requests/new', label: 'طلب احتياج جديد' },
        { href: '/employer/messages', label: 'التواصل مع الإدارة' },
        { href: '/employer/organization', label: 'بيانات جهة العمل' },
        { href: '/employer/notifications', label: 'الإشعارات', badge: unread },
        { href: '/account', label: 'الإعدادات' },
      ]}>{children}</Shell>
    </RequireAccount>
  );
}

/** Administration menu entries follow the staff member's current grants (the API re-checks every call). */
export const adminNav = (s: ReturnType<typeof useStaffSession>['session']): NavItem[] => [
  { href: '/admin', label: 'نظرة عامة', exact: true },
  { href: '/admin/staffing', label: 'طلبات الاحتياج', show: canAny(s, 'ReviewStaffing') },
  { href: '/admin/jobs', label: 'إدارة الإعلانات', show: canAny(s, 'PrepareJob', 'PublishJob', 'EditJob', 'CloseJob', 'ManageApplications') },
  { href: '/admin/applications', label: 'طلبات التوظيف', show: canAny(s, 'ManageApplications') },
  { href: '/admin/interviews', label: 'المقابلات', show: canAny(s, 'CoordinateInterviews') },
  { href: '/admin/messages', label: 'المراسلات', show: canAny(s, 'ReviewStaffing') },
  { href: '/admin/users', label: 'المستخدمون', show: canAny(s, 'ManageUsers') },
  { href: '/admin/organizations', label: 'الشركات', show: canAny(s, 'ReviewOrganizations') },
  { href: '/admin/verifications', label: 'طلبات التحقق', show: canAny(s, 'ReviewOrganizations') },
  { href: '/admin/reports', label: 'البلاغات', show: canAny(s, 'ReviewReports') },
  { href: '/admin/staff', label: 'الأدوار والصلاحيات', show: canAny(s, 'ManageStaff') },
  { href: '/admin/audit', label: 'سجل التدقيق', show: canAny(s, 'ReadAudit') },
  { href: '/admin/stats', label: 'الإحصاءات', show: canSeeTotals(s) },
  { href: '/admin/privacy', label: 'الخصوصية', show: canAny(s, 'ManagePrivacy') },
  { href: '/admin/settings', label: 'الإعدادات' },
  { href: '/admin/health', label: 'صحة النظام', show: canAny(s, 'ReadAudit') },
];

/** Administration shell. */
export function AdminShell({ children }: { children: ReactNode }) {
  const { session, ready, signOut } = useStaffSession();
  const router = useRouter();
  const path = usePathname();
  useEffect(() => { if (ready && !session) router.replace(`/admin/login?next=${encodeURIComponent(path)}`); }, [ready, session, router, path]);
  if (!ready || !session) return <div className="container"><Loading /></div>;
  return (
    <Shell title="إدارة الربيع" crumb="إدارة المنصة" home="/admin" account="/admin/me" onSignOut={async () => { await signOut(); router.push('/admin/login'); }} nav={adminNav(session)}>{children}</Shell>
  );
}
