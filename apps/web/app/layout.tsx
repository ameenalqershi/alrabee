import type { Metadata } from 'next';
import type { ReactNode } from 'react';
import './globals.css';
import { Providers } from './providers';
export const metadata: Metadata = {title:'الربيع | ALRABEE',description:'منصة الربيع للتوظيف المركزي'};
export default function RootLayout({children}: {children: ReactNode}) {
  return <html lang="ar" dir="rtl"><body><Providers>{children}</Providers></body></html>;
}
