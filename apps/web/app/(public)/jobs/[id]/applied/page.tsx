'use client';
import Link from 'next/link';
import { useSearchParams } from 'next/navigation';
import { Suspense } from 'react';

function Done() {
  const app = useSearchParams().get('application');
  return (
    <div className="state" style={{ marginTop: 48 }}>
      <div className="icon ok">✓</div>
      <h1>تم إرسال طلبك بنجاح</h1>
      <p>يمكنك متابعة حالة طلبك من صفحة طلباتي. سنُعلمك بأي تحديث عبر الإشعارات.</p>
      <div className="row">
        <Link className="btn" href={app ? `/candidate/applications/${app}` : '/candidate/applications'}>متابعة طلباتي</Link>
        <Link className="btn ghost" href="/jobs">العودة إلى الوظائف</Link>
      </div>
    </div>
  );
}
export default function Applied() { return <Suspense><Done /></Suspense>; }
