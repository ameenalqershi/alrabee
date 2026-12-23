import Link from 'next/link';
/** S05 — not found inside the public layout (header and footer already present). */
export default function PublicNotFound() {
  return (
    <div className="state" style={{ marginTop: 40 }}>
      <div className="icon accent">404</div>
      <h1>الصفحة غير موجودة</h1>
      <p>ربما نُقلت الصفحة أو أُغلق الإعلان أو أن الرابط غير صحيح.</p>
      <div className="row"><Link className="btn" href="/">الصفحة الرئيسية</Link><Link className="btn ghost" href="/jobs">تصفح الوظائف</Link></div>
    </div>
  );
}
