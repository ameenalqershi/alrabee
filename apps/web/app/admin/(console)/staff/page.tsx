'use client';
import { useState } from 'react';
import { api, req, type Schemas } from '@/lib/api/client';
import { useAsync, errorText } from '@/lib/hooks';
import { useStaffSession } from '@/lib/session';
import { permissions, dateTime, date } from '@/lib/format';
import { Alert, Confirm, Empty, Failure, Loading, PageHead, useToast } from '@/components/ui';

type Member = Schemas['StaffMemberSummary'];
type Perm = Schemas['ReplacePermissionsRequest']['permissions'][number];
const groups = [...new Set(Object.values(permissions).map(p => p.group))];

/** A15 / A16 — staff members, permission grants and disabling. New staff are provisioned offline by operations. */
export default function Staff() {
  const { session } = useStaffSession();
  const toast = useToast();
  const list = useAsync(() => req(() => api.GET('/api/v1/staff/web/members')), []);
  const [edit, setEdit] = useState<{ m: Member; perms: Set<string> } | null>(null);
  const [disable, setDisable] = useState<Member | null>(null);
  const [pending, setPending] = useState(false);
  const [error, setError] = useState<string>();

  async function save() {
    if (!edit) return;
    setPending(true); setError(undefined);
    try {
      await req(() => api.PUT('/api/v1/staff/web/accounts/{userId}/permissions', { params: { path: { userId: edit.m.userId } }, body: { permissions: [...edit.perms] as Perm[] } }));
      list.set((list.data ?? []).map(m => (m.userId === edit.m.userId ? { ...m, permissions: [...edit.perms] } : m))); setEdit(null); toast('تم تحديث الصلاحيات؛ تسري فوراً');
    } catch (e) { setError(errorText(e, { 409: 'لا يمكن إزالة آخر صلاحية لإدارة الموظفين أو تعديل حساب معطّل.' })); } finally { setPending(false); }
  }
  async function doDisable() {
    if (!disable) return;
    setPending(true); setError(undefined);
    try { await req(() => api.POST('/api/v1/staff/web/accounts/{userId}/disable', { params: { path: { userId: disable.userId } } })); list.set((list.data ?? []).map(m => (m.userId === disable.userId ? { ...m, enabled: false } : m))); setDisable(null); toast('تم تعطيل الحساب وإنهاء جلساته'); }
    catch (e) { setError(errorText(e, { 409: 'لا يمكن تعطيل هذا الحساب (مثلاً آخر مسؤول عن إدارة الموظفين).' })); } finally { setPending(false); }
  }

  return (
    <>
      <PageHead title="الأدوار والصلاحيات" subtitle="امنح كل موظف أقل صلاحيات يحتاجها. يعيد الخادم التحقق مع كل عملية." />
      <Alert tone="info">إضافة موظف جديد تتم عبر فريق التشغيل (إنشاء الحساب وتسجيل جهاز المصادقة بشكل آمن خارج المنصة)، ثم تُدار صلاحياته من هنا.</Alert>
      {list.loading ? <Loading /> : list.error ? <Failure error={list.error} retry={list.reload} signInHref="/admin/login" /> : !list.data!.length ? <Empty icon="👥" title="لا يوجد موظفون" /> : (
        <div className="table-wrap mt-16"><table className="table">
          <thead><tr><th>الموظف</th><th>الصلاحيات</th><th>آخر دخول</th><th>الحالة</th><th><span className="sr-only">إجراءات</span></th></tr></thead>
          <tbody>{list.data!.map(m => (
            <tr key={m.userId}>
              <td><span className="bold">{m.displayName}</span>{m.userId === session?.userId && <span className="badge ok" style={{ marginInlineStart: 6 }}>أنت</span>}<div className="muted small ltr" style={{ textAlign: 'start' }}>{m.email}</div></td>
              <td><span className="bold">{m.permissions.length}</span> <span className="muted small">/ 14</span></td>
              <td className="muted">{m.lastSignInAt ? dateTime(m.lastSignInAt) : 'لم يدخل بعد'}<div className="small">أُنشئ {date(m.createdAt)}</div></td>
              <td>{m.enabled ? <span className="badge ok">مفعّل</span> : <span className="badge">معطّل</span>}</td>
              <td className="row">{m.enabled && <>
                {m.userId === session?.userId ? <span className="muted small">يعدّل صلاحياتك موظف آخر.</span> : <button className="btn ghost small" onClick={() => { setError(undefined); setEdit({ m, perms: new Set(m.permissions) }); }}>الصلاحيات</button>}
                {m.userId !== session?.userId && <button className="btn ghost small danger-text" onClick={() => { setError(undefined); setDisable(m); }}>تعطيل</button>}</>}</td>
            </tr>
          ))}</tbody>
        </table></div>
      )}
      {edit && (
        <div className="dialog-backdrop" onMouseDown={e => { if (e.target === e.currentTarget && !pending) setEdit(null); }}>
          <div className="dialog" role="dialog" aria-modal="true" aria-labelledby="perm-title" style={{ maxWidth: 640 }}>
            <h2 id="perm-title">صلاحيات {edit.m.displayName}</h2>
            {groups.map(g => (
              <fieldset key={g} style={{ border: 0, padding: 0, margin: '12px 0' }}>
                <legend className="bold">{g}</legend>
                <div className="grid-2">{Object.entries(permissions).filter(([, p]) => p.group === g).map(([k, p]) => (
                  <label key={k} className="check"><input type="checkbox" checked={edit.perms.has(k)} onChange={e => { const s = new Set(edit.perms); if (e.target.checked) s.add(k); else s.delete(k); setEdit({ ...edit, perms: s }); }} /><span>{p.label}</span></label>
                ))}</div>
              </fieldset>
            ))}
            <p className="muted small">حفظ صلاحيات مختلفة ينهي جلسات الموظف الحالية، فيسجل الدخول من جديد.</p>
            {error && <Alert>{error}</Alert>}
            <div className="form-actions"><button className="btn" onClick={save} disabled={pending}>{pending && <span className="spinner" />}حفظ الصلاحيات</button><button className="btn ghost" onClick={() => setEdit(null)} disabled={pending}>إلغاء</button></div>
          </div>
        </div>
      )}
      <Confirm open={!!disable} title={`تعطيل حساب ${disable?.displayName ?? ''}؟`} text="سيُمنع الموظف من الدخول وتُنهى جلساته فوراً. لا يمكن إعادة التفعيل من هنا." confirmLabel="تعطيل" danger
        pending={pending} error={error} onCancel={() => { setDisable(null); setError(undefined); }} onConfirm={doDisable} />
    </>
  );
}
