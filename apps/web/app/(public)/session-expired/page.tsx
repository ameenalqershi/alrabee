import Link from 'next/link';
export const metadata = { title: 'انتهت الجلسة — الربيع' };
export default function SessionExpired() {
  return (
    <div className="state" style={{ marginTop: 48 }}>
      <div className="icon">⏱</div>
      <h1>انتهت صلاحية الجلسة</h1>
      <p>لحماية حسابك تنتهي الجلسة بعد فترة من عدم النشاط. سجّل الدخول من جديد للمتابعة من حيث توقفت.</p>
      <div className="row"><Link className="btn" href="/login?expired=1">تسجيل الدخول</Link><Link className="btn ghost" href="/">الصفحة الرئيسية</Link></div>
    </div>
  );
}
