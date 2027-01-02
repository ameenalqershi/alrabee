import { api, req, type Schemas } from './api/client';

/** Pages through an id-ordered staff list endpoint that takes `after` and returns up to `size` rows. */
export async function pageAll<T extends { id: string }>(fetch: (after?: string) => Promise<T[]>, size = 50, maxPages = 20): Promise<T[]> {
  const out: T[] = []; let after: string | undefined;
  for (let i = 0; i < maxPages; i++) {
    const page = await fetch(after); out.push(...page);
    if (page.length < size) break; after = page[page.length - 1].id;
  }
  return out;
}

export const allJobs = () => pageAll<Schemas['JobSnapshot']>(after => req(() => api.GET('/api/v1/staff/web/jobs', { params: { query: { after } } })))
  .then(x => x.sort((a, b) => +new Date(b.createdAt) - +new Date(a.createdAt)));
export const allOrganizations = () => pageAll<Schemas['OrganizationSnapshot']>(after => req(() => api.GET('/api/v1/staff/web/organizations', { params: { query: { after } } })));

/** Organization names for staff screens; empty map when the member lacks ReviewOrganizations. */
export async function orgNames(): Promise<Map<string, string>> {
  try { return new Map((await allOrganizations()).map(o => [o.id, o.name])); } catch { return new Map(); }
}

/** Arabic names for audited actions, shared wording with the mobile administration app. */
export const auditActions: Record<string, string> = {
  Create: 'إنشاء',
  Edit: 'تعديل',
  SubmitForPublication: 'إرسال للنشر',
  Publish: 'نشر',
  Reject: 'رفض',
  Close: 'إغلاق',
  Expire: 'انتهاء المدة',
  BeginReview: 'بدء المراجعة',
  Resolve: 'معالجة البلاغ',
  Dismiss: 'رفض البلاغ',
  Suspend: 'إيقاف الحساب',
  Reinstate: 'إعادة تفعيل الحساب',
  'Application.Submitted': 'تقديم طلب توظيف',
  'Application.BeginReview': 'بدء مراجعة طلب توظيف',
  'Application.MarkInterview': 'نقل طلب إلى المقابلة',
  'Application.Accept': 'قبول مرشح',
  'Application.Reject': 'رفض مرشح',
  'Application.Withdraw': 'سحب طلب توظيف',
  'Application.Evaluated': 'إضافة تقييم داخلي',
  'Application.CandidateRead': 'الاطلاع على ملف مرشح',
  'Application.CvDownloaded': 'الاطلاع على سيرة مرشح',
  'Staff.CvDownloaded': 'الاطلاع على سيرة مرشح',
  'Staff.LoginMfa': 'دخول موظف',
  'Staff.Logout': 'خروج موظف',
  'Staff.Disabled': 'تعطيل موظف',
  'Staff.PermissionsReplaced': 'تغيير صلاحيات موظف',
  'Staff.ProvisionedByOperator': 'إنشاء حساب موظف',
  'Organization.Created': 'تسجيل جهة عمل',
  'Organization.Updated': 'تعديل جهة عمل',
  'Organization.Reviewed': 'مراجعة جهة عمل',
  'Privacy.Exported': 'تصدير بيانات شخصية',
  'Privacy.ErasureRequested': 'طلب حذف حساب',
  'Privacy.ErasureRejected': 'رفض حذف حساب',
  'Privacy.RestrictedErasure': 'تنفيذ حذف حساب',
  'Job.Create': 'إنشاء إعلان',
  'Job.Edit': 'تعديل إعلان',
  'Job.SubmitForPublication': 'إرسال إعلان للنشر',
  'Job.Publish': 'نشر إعلان',
  'Job.Reject': 'رفض إعلان',
  'Job.Close': 'إغلاق إعلان',
  'Job.Expire': 'انتهاء مدة إعلان',
  'Interview.Invited': 'دعوة إلى مقابلة',
  'Interview.Confirmed': 'تأكيد حضور مقابلة',
  'Interview.Declined': 'اعتذار عن مقابلة',
  'Interview.Cancelled': 'إلغاء مقابلة',
  'Interview.Completed': 'إكمال مقابلة',
  'Interview.ApplicationTerminal': 'إلغاء مقابلة لانتهاء الطلب',
  'Staffing.Submitted': 'إرسال طلب احتياج',
  'Staffing.BeginReview': 'بدء مراجعة طلب احتياج',
  'Staffing.RequestInformation': 'طلب استكمال احتياج',
  'Staffing.Clarify': 'توضيح من جهة العمل',
  'Staffing.Approve': 'اعتماد طلب احتياج',
  'Staffing.Reject': 'رفض طلب احتياج',
  'Staffing.RequestCancellation': 'طلب إلغاء احتياج',
  'Staffing.Cancel': 'إلغاء طلب احتياج',
  'Staffing.MessageSent': 'رسالة على طلب احتياج',
  'Account.Suspend': 'إيقاف حساب',
  'Account.Reinstate': 'إعادة تفعيل حساب',
  'Report.Submitted': 'بلاغ على إعلان',
  'Report.BeginReview': 'بدء مراجعة بلاغ',
  'Report.Resolve': 'معالجة بلاغ',
  'Report.Dismiss': 'رفض بلاغ',
  'Audit.Read': 'قراءة سجل التدقيق',
  'Audit.AccountHistoryRead': 'قراءة سجل حساب',
};
export const actionLabel = (a: string) => auditActions[a] ?? a.replace(/\./g, ' · ');
export const short = (id?: string | null) => (id ? id.slice(0, 8) : '—');

function offsetOf(zone: string, at: Date): string {
  const part = new Intl.DateTimeFormat('en-US', { timeZone: zone, timeZoneName: 'longOffset' }).formatToParts(at).find(p => p.type === 'timeZoneName')?.value ?? 'GMT';
  const m = /GMT([+-]\d{2}):?(\d{2})?/.exec(part);
  return m ? `${m[1]}:${m[2] ?? '00'}` : '+00:00';
}
/**
 * Builds an ISO timestamp for a wall-clock date/time in `zone`, with that zone's own UTC offset.
 * The API rejects appointments whose offset does not match the named time zone.
 */
export function zonedIso(date: string, time: string, zone: string): string {
  const naive = new Date(`${date}T${time}:00Z`);
  let off = offsetOf(zone, naive);
  const sign = off.startsWith('-') ? -1 : 1;
  const [h, m] = off.slice(1).split(':').map(Number);
  const instant = new Date(naive.getTime() - sign * (h * 60 + m) * 60000);
  off = offsetOf(zone, instant); // re-evaluate across DST boundaries
  return `${date}T${time}:00${off}`;
}
export const zones = ['Asia/Aden', 'Asia/Riyadh', 'Asia/Dubai', 'Africa/Cairo', 'Europe/Istanbul', 'Europe/London'];
