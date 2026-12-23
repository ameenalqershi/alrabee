import Link from 'next/link';
import { Brand } from '@/components/chrome';
export const metadata = { title: 'الصفحة غير موجودة — الربيع' };
/** S05 — not found. */
export default function NotFound() {
  return (
    <div className="container">
      <div style={{ paddingTop: 24 }}><Brand /></div>
      <div className="state" style={{ marginTop: 40 }}>
        <div className="icon accent">404</div>
        <h1>الصفحة غير موجودة</h1>
        <p>ربما نُقلت الصفحة أو أُغلق الإعلان أو أن الرابط غير صحيح.</p>
        <div className="row"><Link className="btn" href="/">الصفحة الرئيسية</Link><Link className="btn ghost" href="/jobs">تصفح الوظائف</Link></div>
      </div>
    </div>
  );
}
