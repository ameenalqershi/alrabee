'use client';
import { useState } from 'react';
import { api, req } from '@/lib/api/client';
import { useAsync, errorText } from '@/lib/hooks';
import { Alert, Failure, Loading, PageHead, useToast } from '@/components/ui';

/** C24 — notification preferences. Only application status emails are optional; security mail is always sent. */
export default function NotificationPrefs() {
  const toast = useToast();
  const prefs = useAsync(() => req(() => api.GET('/api/v1/web/notifications/preferences')), []);
  const [pending, setPending] = useState(false);
  const [error, setError] = useState<string>();
  async function toggle(value: boolean) {
    setPending(true); setError(undefined);
    try { await req(() => api.PUT('/api/v1/web/notifications/preferences', { body: { applicationStatusUpdates: value } })); prefs.set({ applicationStatusUpdates: value }); toast('تم حفظ التفضيلات'); }
    catch (e) { setError(errorText(e)); } finally { setPending(false); }
  }
  if (prefs.loading) return <Loading rows={1} />;
  if (prefs.error) return <Failure error={prefs.error} retry={prefs.reload} />;
  return (
    <>
      <PageHead title="تفضيلات الإشعارات" subtitle="اختر ما يصلك من تنبيهات." />
      <div className="card stack">
        <label className="switch-row">
          <span><span className="bold" id="pref-status">تحديثات حالة الطلبات والمقابلات</span><br /><span className="muted small" id="pref-status-hint">إشعار عند استلام طلبك أو تغيّر حالته أو جدولة مقابلة.</span></span>
          <input type="checkbox" role="switch" className="switch" aria-labelledby="pref-status" aria-describedby="pref-status-hint" checked={prefs.data!.applicationStatusUpdates} disabled={pending} onChange={e => toggle(e.target.checked)} />
        </label>
        <div className="divider" />
        <div className="switch-row" aria-disabled>
          <span><span className="bold">رسائل الأمان والحساب</span><br /><span className="muted small">تأكيد البريد واستعادة كلمة المرور؛ لا يمكن إيقافها لحماية حسابك.</span></span>
          <input type="checkbox" role="switch" className="switch" checked disabled aria-label="رسائل الأمان دائماً مفعلة" />
        </div>
        {error && <Alert>{error}</Alert>}
      </div>
    </>
  );
}
