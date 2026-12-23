'use client';
import { EmployerShell } from '@/components/chrome';
import { PublicSessionProvider } from '@/lib/session';

export default function EmployerLayout({ children }: { children: React.ReactNode }) {
  return <PublicSessionProvider><EmployerShell>{children}</EmployerShell></PublicSessionProvider>;
}
