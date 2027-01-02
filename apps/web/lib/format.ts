// Arabic labels for API enumerations and locale-aware formatting (Western digits, as in the approved design).
export const employmentTypes = {
  FullTime: 'دوام كامل', PartTime: 'دوام جزئي', Contract: 'عقد', Internship: 'تدريب', Temporary: 'مؤقت',
} as const;
export const workModes = { OnSite: 'حضوري', Remote: 'عن بُعد', Hybrid: 'هجين' } as const;
export const categories = ['تقنية', 'محاسبة', 'تسويق', 'تصميم', 'إدارة', 'مبيعات', 'هندسة', 'تعليم', 'صحة'] as const;
export const cities = ['صنعاء', 'عدن', 'تعز', 'الحديدة', 'إب', 'المكلا', 'ذمار', 'مأرب'] as const;

type Tone = 'ok' | 'warn' | 'danger' | 'info' | 'accent' | '';
export type Label = { text: string; tone: Tone };

export const staffingStatus: Record<string, Label> = {
  Submitted: { text: 'تم الاستلام', tone: 'info' },
  UnderReview: { text: 'قيد المراجعة', tone: 'warn' },
  NeedsInformation: { text: 'مطلوب استكمال', tone: 'accent' },
  Approved: { text: 'معتمد', tone: 'ok' },
  Rejected: { text: 'مرفوض', tone: 'danger' },
  CancellationRequested: { text: 'طلب إلغاء قيد المراجعة', tone: 'warn' },
  Cancelled: { text: 'ملغى', tone: '' },
};
export const applicationStatus: Record<string, Label> = {
  Submitted: { text: 'تم استلام الطلب', tone: 'info' },
  Review: { text: 'قيد المراجعة', tone: 'warn' },
  Interview: { text: 'دعوة للمقابلة', tone: 'accent' },
  Accepted: { text: 'مقبول', tone: 'ok' },
  Rejected: { text: 'غير مقبول', tone: 'danger' },
  Withdrawn: { text: 'مسحوب', tone: '' },
};
export const jobStatus: Record<string, Label> = {
  Draft: { text: 'مسودة', tone: '' },
  Pending: { text: 'بانتظار النشر', tone: 'warn' },
  Published: { text: 'منشور', tone: 'ok' },
  Closed: { text: 'مغلق', tone: 'info' },
  Rejected: { text: 'مرفوض', tone: 'danger' },
};
export const organizationStatus: Record<string, Label> = {
  Pending: { text: 'بانتظار التحقق', tone: 'warn' },
  Verified: { text: 'موثقة', tone: 'ok' },
  Suspended: { text: 'موقوفة', tone: 'danger' },
};
export const interviewStatus: Record<string, Label> = {
  Invited: { text: 'بانتظار ردك', tone: 'accent' },
  Confirmed: { text: 'مؤكدة', tone: 'ok' },
  Declined: { text: 'معتذر عنها', tone: 'danger' },
  Cancelled: { text: 'ملغاة', tone: '' },
  Completed: { text: 'مكتملة', tone: 'info' },
};
/** Same states worded for staff screens. */
export const staffInterviewStatus: Record<string, Label> = { ...interviewStatus, Invited: { text: 'بانتظار رد المرشح', tone: 'accent' }, Declined: { text: 'اعتذر المرشح', tone: 'danger' } };
export const reportStatus: Record<string, Label> = {
  Submitted: { text: 'مفتوح', tone: 'accent' },
  Review: { text: 'قيد المراجعة', tone: 'warn' },
  Resolved: { text: 'تمت المعالجة', tone: 'ok' },
  Dismissed: { text: 'مرفوض', tone: '' },
};
export const reportCategories = { Misleading: 'معلومات مضللة', Fraud: 'احتيال', Inappropriate: 'محتوى غير لائق', Other: 'سبب آخر' } as const;
export const privacyStatus: Record<string, Label> = {
  Pending: { text: 'بانتظار المراجعة', tone: 'warn' },
  RestrictedErasure: { text: 'تم الحذف المقيّد', tone: 'ok' },
  Rejected: { text: 'مرفوض', tone: 'danger' },
};
export const cvStatus: Record<string, Label> = {
  Clean: { text: 'جاهزة', tone: 'ok' },
  Quarantined: { text: 'قيد الفحص الأمني', tone: 'warn' },
  Rejected: { text: 'مرفوضة أمنياً', tone: 'danger' },
};
export const accountKinds = { Candidate: 'باحث عن عمل', Employer: 'صاحب عمل' } as const;
export const senderRoles: Record<string, string> = { Staff: 'إدارة الربيع', Employer: 'جهة العمل' };
export const notificationTitle = (type: string) =>
  type === 'Application.Submitted' ? 'تم استلام طلبك'
    : type.startsWith('Application.') ? 'تحديث على طلب التوظيف'
    : type === 'Staffing.Message' ? 'رسالة من إدارة الربيع'
    : type === 'Interview.Invited' ? 'دعوة مقابلة'
    : type.startsWith('Interview.') ? 'تحديث على المقابلة'
    : 'إشعار';

export const permissions: Record<string, { label: string; group: string }> = {
  ReviewStaffing: { label: 'مراجعة طلبات الاحتياج', group: 'التوظيف' },
  PrepareJob: { label: 'إعداد الإعلانات', group: 'الإعلانات' },
  PublishJob: { label: 'نشر الإعلانات', group: 'الإعلانات' },
  EditJob: { label: 'تعديل الإعلانات', group: 'الإعلانات' },
  CloseJob: { label: 'إغلاق الإعلانات', group: 'الإعلانات' },
  ManageApplications: { label: 'إدارة طلبات التوظيف', group: 'التوظيف' },
  ReadCandidateDocuments: { label: 'الاطلاع على السير الذاتية', group: 'التوظيف' },
  CoordinateInterviews: { label: 'تنسيق المقابلات', group: 'التوظيف' },
  ReviewOrganizations: { label: 'التحقق من الشركات', group: 'المراجعة' },
  ManageUsers: { label: 'إدارة المستخدمين', group: 'المراجعة' },
  ReviewReports: { label: 'معالجة البلاغات', group: 'المراجعة' },
  ReadAudit: { label: 'قراءة سجل التدقيق والتشغيل', group: 'الحوكمة' },
  ManageStaff: { label: 'إدارة الموظفين والصلاحيات', group: 'الحوكمة' },
  ManagePrivacy: { label: 'طلبات الخصوصية', group: 'الحوكمة' },
};
export type Permission = keyof typeof permissions;

const dateFmt = new Intl.DateTimeFormat('ar', { day: 'numeric', month: 'long', year: 'numeric', numberingSystem: 'latn' });
const shortFmt = new Intl.DateTimeFormat('ar', { day: 'numeric', month: 'long', numberingSystem: 'latn' });
const timeFmt = new Intl.DateTimeFormat('ar', { day: 'numeric', month: 'long', year: 'numeric', hour: 'numeric', minute: '2-digit', numberingSystem: 'latn' });
const numFmt = new Intl.NumberFormat('en-US');

export const date = (v?: string | null) => (v ? dateFmt.format(new Date(v)) : '—');
export const shortDate = (v?: string | null) => (v ? shortFmt.format(new Date(v)) : '—');
export const dateTime = (v?: string | null) => (v ? timeFmt.format(new Date(v)) : '—');
export const num = (v?: number | null) => (v == null ? '—' : numFmt.format(v));
export function inZone(v: string, timeZone: string) {
  try {
    return new Intl.DateTimeFormat('ar', { weekday: 'long', day: 'numeric', month: 'long', hour: 'numeric', minute: '2-digit', timeZone, numberingSystem: 'latn' }).format(new Date(v));
  } catch { return dateTime(v); }
}
// Arabic number agreement: [one, two, plural for 3–10, singular for 11 and more].
const nouns = {
  minute: ['دقيقة', 'دقيقتين', 'دقائق', 'دقيقة'], hour: ['ساعة', 'ساعتين', 'ساعات', 'ساعة'], day: ['يوم', 'يومين', 'أيام', 'يوماً'],
  year: ['سنة واحدة', 'سنتان', 'سنوات', 'سنة'], job: ['وظيفة واحدة', 'وظيفتان', 'وظائف', 'وظيفة'],
  openJob: ['وظيفة مفتوحة واحدة', 'وظيفتان مفتوحتان', 'وظائف مفتوحة', 'وظيفة مفتوحة'],
  employee: ['موظف واحد', 'موظفان', 'موظفين', 'موظفاً'],
} as const;
export function counted(n: number, noun: keyof typeof nouns): string {
  const [one, two, few, many] = nouns[noun];
  const tail = n % 100;
  return n === 1 ? one : n === 2 ? two : `${num(n)} ${tail >= 3 && tail <= 10 ? few : many}`;
}
export const experience = (years?: number | null) =>
  years == null ? 'غير محددة' : years === 0 ? 'بدون خبرة' : `${counted(years, 'year')} على الأقل`;
/** Accepts local Yemeni numbers, 00 prefixes, separators and Arabic digits; returns the international form the API stores. */
export function normalizePhone(value: string): string {
  const v = value.replace(/[٠-٩]/g, c => String(c.charCodeAt(0) - 0x660)).replace(/[۰-۹]/g, c => String(c.charCodeAt(0) - 0x6f0)).replace(/[\s\-()]/g, '').replace(/^00/, '+');
  return /^0?7\d{8}$/.test(v) ? `+967${v.slice(-9)}` : v;
}
export const phoneOk = (v: string) => /^\+[1-9]\d{6,14}$/.test(normalizePhone(v));
export const phoneHint = 'أدخل رقماً يمنياً مثل 771234567 أو رقماً دولياً يبدأ بـ ‎+.';
export function ago(v?: string | null) {
  if (!v) return '—';
  const s = (Date.now() - new Date(v).getTime()) / 1000;
  if (s < 60) return 'الآن';
  if (s < 3600) return `منذ ${counted(Math.floor(s / 60), 'minute')}`;
  if (s < 86400) return `منذ ${counted(Math.floor(s / 3600), 'hour')}`;
  if (s < 86400 * 7) return `منذ ${counted(Math.floor(s / 86400), 'day')}`;
  return date(v);
}
/** Short human reference shown in lists, derived from the UUID (the UUID stays the real identifier). */
export const ref = (prefix: string, id?: string | null) => (id ? `${prefix}-${id.replace(/-/g, '').slice(0, 6).toUpperCase()}` : '');
export const jobMeta = (j: { city?: string | null; employmentType?: string | null; workMode?: string | null }) =>
  [j.workMode === 'Remote' ? workModes.Remote : j.city, employmentTypes[j.employmentType as keyof typeof employmentTypes] ?? j.employmentType,
    j.workMode && j.workMode !== 'Remote' ? workModes[j.workMode as keyof typeof workModes] : null].filter(Boolean).join(' · ');
export const isUuid = (v: string) => /^[0-9a-f]{8}-(?:[0-9a-f]{4}-){3}[0-9a-f]{12}$/i.test(v);
