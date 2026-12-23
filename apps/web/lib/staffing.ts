import { api, req, type Schemas } from './api/client';

export type Staffing = Schemas['StaffingSnapshot'];
export type StaffingDetails = Schemas['StaffingDetailsInput'];

/** Pages through the id-ordered staffing list (50 per page) and returns newest activity first. */
export async function allStaffing(staff: boolean, organization?: string, maxPages = 20): Promise<Staffing[]> {
  const out: Staffing[] = [];
  let after: string | undefined;
  for (let i = 0; i < maxPages; i++) {
    const page: Staffing[] = staff
      ? await req(() => api.GET('/api/v1/staff/web/staffing-requests', { params: { query: { organization, after } } }))
      : await req(() => api.GET('/api/v1/web/employer/staffing-requests', { params: { query: { organization, after } } }));
    out.push(...page);
    if (page.length < 50) break;
    after = page[page.length - 1].id;
  }
  return out.sort((a, b) => +new Date(b.updatedAt) - +new Date(a.updatedAt));
}

export const emptyDetails = (): StaffingDetails => ({ title: '', headcount: 1, city: '', employmentType: 'FullTime', requirements: '', workMode: 'OnSite' });
export const detailsOf = (s: Staffing): StaffingDetails => ({ title: s.title, headcount: s.headcount, city: s.city, employmentType: s.employmentType, requirements: s.requirements, workMode: s.workMode ?? null });

export function validateDetails(d: StaffingDetails): Partial<Record<keyof StaffingDetails, string>> {
  return {
    title: !d.title.trim() ? 'المسمى المطلوب إلزامي.' : d.title.length > 200 ? 'الحد الأقصى 200 حرف.' : undefined,
    headcount: !Number.isInteger(d.headcount) || d.headcount < 1 || d.headcount > 1000 ? 'العدد بين 1 و1000.' : undefined,
    city: !d.city.trim() ? 'المدينة مطلوبة.' : undefined,
    requirements: d.requirements.trim().length < 20 ? 'اكتب المتطلبات بتفصيل كافٍ (20 حرفاً على الأقل).' : undefined,
  };
}
export const seenKey = (user: string) => `alrabee.employer.seen.${user}`;
