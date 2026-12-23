'use client';
import Link from 'next/link';
import { useParams } from 'next/navigation';
import { ref } from '@/lib/format';

/** R05 — confirmation after a staffing request is received. */
export default function Submitted() {
  const { id } = useParams<{ id: string }>();
  return (
    <div className="state" style={{ marginTop: 40 }}>
      <div className="icon ok">✓</div>
      <h1>تم إرسال طلبك إلى الإدارة</h1>
      <p>رقم الطلب <span className="bold ltr">{ref('REQ', id)}</span>. لن يُنشر إعلان تلقائياً؛ ستراجع الإدارة احتياجك وتتواصل معك.</p>
      <div className="row"><Link className="btn" href={`/employer/requests/${id}`}>عرض الطلب</Link><Link className="btn ghost" href="/employer/requests">متابعة طلباتي</Link></div>
    </div>
  );
}
