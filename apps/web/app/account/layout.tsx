'use client';
import { useRouter } from 'next/navigation';
import { Shell } from '@/components/chrome';
import { Loading } from '@/components/ui';
import { PublicSessionProvider, usePublicSession } from '@/lib/session';
import { useEffect } from 'react';
import { usePathname } from 'next/navigation';

function AccountShell({ children }: { children: React.ReactNode }) {
  const { session, ready, signOut } = usePublicSession();
  const router = useRouter();
  const path = usePathname();
  useEffect(() => { if (ready && !session) router.replace(`/login?next=${encodeURIComponent(path)}`); }, [ready, session, router, path]);
  if (!ready || !session) return <div className="container"><Loading /></div>;
  const home = session.accountKind === 'Employer' ? '/employer' : '/candidate';
  return (
    <Shell title="الحساب والمساعدة" crumb="الحساب والمساعدة" home={home} onSignOut={async () => { await signOut(); router.push('/'); }} nav={[
      { href: home, label: 'لوحتي' },
      { href: '/account', label: 'الأمان والجلسات', exact: true },
      { href: '/account/notifications', label: 'تفضيلات الإشعارات' },
      { href: '/account/privacy', label: 'الخصوصية وبياناتي' },
      { href: '/help', label: 'المساعدة' },
    ]}>{children}</Shell>
  );
}

export default function AccountLayout({ children }: { children: React.ReactNode }) {
  return <PublicSessionProvider><AccountShell>{children}</AccountShell></PublicSessionProvider>;
}
