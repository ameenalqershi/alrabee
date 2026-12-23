import type { Metadata, Viewport } from 'next';
import './globals.css';
import { ToastProvider } from '@/components/ui';

export const metadata: Metadata = {
  title: { default: 'الربيع — منصة وساطة التوظيف', template: '%s · الربيع' },
  description: 'الربيع منصة وساطة توظيف مركزية: ابحث عن الوظائف المنشورة وقدّم عليها، وأرسل احتياجك الوظيفي إلى إدارة الربيع.',
};
export const viewport: Viewport = { themeColor: '#202124', width: 'device-width', initialScale: 1 };

export default function RootLayout({ children }: { children: React.ReactNode }) {
  return (
    <html lang="ar" dir="rtl">
      <body>
        <a href="#main" className="skip-link">انتقل إلى المحتوى</a>
        <ToastProvider>{children}</ToastProvider>
      </body>
    </html>
  );
}
