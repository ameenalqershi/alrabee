import { PublicFooter, PublicHeader } from '@/components/chrome';
import { PublicSessionProvider } from '@/lib/session';

export default function PublicLayout({ children }: { children: React.ReactNode }) {
  return (
    <PublicSessionProvider>
      <PublicHeader />
      <main id="main" className="container" style={{ minHeight: 'calc(100vh - 180px)' }}>{children}</main>
      <PublicFooter />
    </PublicSessionProvider>
  );
}
