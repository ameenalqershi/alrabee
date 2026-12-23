'use client';
import { AdminShell } from '@/components/chrome';
export default function ConsoleLayout({ children }: { children: React.ReactNode }) {
  return <AdminShell>{children}</AdminShell>;
}
