'use client';
import Link from 'next/link';
import { useState, type FormEvent } from 'react';
import { api, req, type Schemas } from '@/lib/api/client';
import { usePaged } from '@/lib/hooks';
import { accountKinds, date } from '@/lib/format';
import { Empty, Failure, LoadMore, Loading, PageHead } from '@/components/ui';

type Kind = 'Candidate' | 'Employer'; type State = 'Active' | 'Suspended' | 'Unconfirmed';

/** A02 — public accounts directory with search, kind and state filters. */
export default function Users() {
  const [draft, setDraft] = useState('');
  const [f, setF] = useState<{ q: string; kind: Kind | ''; state: State | '' }>({ q: '', kind: '', state: '' });
  const page = usePaged<Schemas['StaffAccountSummary'], string>(after => req(() => api.GET('/api/v1/staff/web/accounts', { params: { query: {
    q: f.q || undefined, kind: f.kind || undefined, state: f.state || undefined, after: after ?? undefined, limit: 25 } } })), [f.q, f.kind, f.state]);
  const submit = (e: FormEvent) => { e.preventDefault(); setF({ ...f, q: draft.trim() }); };
  return (
    <>
      <PageHead title="المستخدمون" subtitle="حسابات الباحثين عن عمل وأصحاب العمل." />
      <form className="card tight row" onSubmit={submit} role="search" style={{ marginBottom: 16 }}>
        <input className="input" style={{ flex: 2, minWidth: 200 }} placeholder="ابحث بالاسم أو البريد" aria-label="بحث" maxLength={100} value={draft} onChange={e => setDraft(e.target.value)} />
        <select className="select" aria-label="نوع الحساب" value={f.kind} onChange={e => setF({ ...f, kind: e.target.value as Kind | '' })}><option value="">كل الأنواع</option><option value="Candidate">باحث عن عمل</option><option value="Employer">صاحب عمل</option></select>
        <select className="select" aria-label="الحالة" value={f.state} onChange={e => setF({ ...f, state: e.target.value as State | '' })}><option value="">كل الحالات</option><option value="Active">نشط</option><option value="Suspended">موقوف</option><option value="Unconfirmed">غير مؤكد</option></select>
        <button className="btn">بحث</button>
      </form>
      {page.loading ? <Loading /> : page.error ? <Failure error={page.error} retry={page.reload} signInHref="/admin/login" /> : !page.items.length ? <Empty icon="👤" title="لا يوجد مستخدمون مطابقون" /> : (
        <>
          <div className="table-wrap"><table className="table">
            <thead><tr><th>المستخدم</th><th>النوع</th><th>الحالة</th><th>التسجيل</th><th><span className="sr-only">فتح</span></th></tr></thead>
            <tbody>{page.items.map(u => (
              <tr key={u.userId}>
                <td><span className="bold">{u.erased ? 'حساب محذوف' : u.displayName}</span><div className="muted small ltr" style={{ textAlign: 'start' }}>{u.email ?? '—'}</div></td>
                <td>{accountKinds[u.kind]}</td>
                <td>{u.erased ? <span className="badge">محذوف</span> : u.suspended ? <span className="badge danger">موقوف</span> : !u.emailConfirmed ? <span className="badge warn">غير مؤكد</span> : <span className="badge ok">نشط</span>}</td>
                <td className="muted">{date(u.createdAt)}</td>
                <td><Link className="btn ghost small" href={`/admin/users/${u.userId}`}>التفاصيل</Link></td>
              </tr>
            ))}</tbody>
          </table></div>
          <LoadMore hasMore={page.hasMore} loading={page.loadingMore} onClick={page.loadMore} count={page.items.length} noun="مستخدم" />
        </>
      )}
    </>
  );
}
