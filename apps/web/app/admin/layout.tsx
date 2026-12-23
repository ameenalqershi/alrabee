import { StaffSessionProvider } from '@/lib/session';
export const metadata = { title: 'إدارة الربيع', robots: { index: false, follow: false } };
export default function AdminRoot({ children }: { children: React.ReactNode }) {
  return <StaffSessionProvider>{children}</StaffSessionProvider>;
}
