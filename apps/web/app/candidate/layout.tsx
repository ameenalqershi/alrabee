'use client';
import { CandidateShell } from '@/components/chrome';
import { PublicSessionProvider } from '@/lib/session';

export default function CandidateLayout({ children }: { children: React.ReactNode }) {
  return <PublicSessionProvider><CandidateShell>{children}</CandidateShell></PublicSessionProvider>;
}
