'use client';
import Link from 'next/link';
import { useEffect } from 'react';
/** S06 — unexpected error boundary; no technical details are shown to users. */
export default function ErrorPage({ error, reset }: { error: Error & { digest?: string }; reset: () => void }) {
  useEffect(() => { console.error(error); }, [error]);
  return (
    <div className="container">
      <div className="state" style={{ marginTop: 48 }}>
        <div className="icon">!</div>
        <h1>حدث خطأ غير متوقع</h1>
        <p>لم نتمكن من عرض هذه الصفحة. أعد المحاولة، وإن تكرر الخطأ عد لاحقاً.{error.digest && <><br /><span className="small ltr">ref: {error.digest}</span></>}</p>
        <div className="row"><button className="btn" onClick={reset}>إعادة المحاولة</button><Link className="btn ghost" href="/">الصفحة الرئيسية</Link></div>
      </div>
    </div>
  );
}
