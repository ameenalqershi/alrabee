import { Configuration, PublicJobsApi, type PublicJobSummary, type SearchPublicJobsRequest } from '@alrabee/api-client';

export type JobFilters = Omit<SearchPublicJobsRequest, 'beforeId' | 'beforePublishedAt'>;
export type JobCursor = {id:string; publishedAt:string};
export type JobPage = {items:PublicJobSummary[];next:JobCursor|null};
export const confidentialEmployer = 'جهة عمل سرية';
const modes: Record<string,string> = {OnSite:'حضوري',Remote:'عن بُعد',Hybrid:'هجين'};
const employment: Record<string,string> = {FullTime:'دوام كامل',PartTime:'دوام جزئي',Contract:'عقد',Internship:'تدريب',Temporary:'مؤقت'};
export function jobMeta(job:PublicJobSummary):string {
 const location=job.city.trim();
 const mode=job.workMode===null?'نمط العمل غير محدد':modes[job.workMode] ?? 'نمط العمل غير محدد';
 const parts=job.workMode==='Remote'&&!location?['عن بُعد — غير مقيد بمدينة']:[location,mode].filter(Boolean);
 return [...parts,employment[job.employmentType]??job.employmentType].filter(Boolean).join(' · ');
}
// Preserve sub-millisecond PostgreSQL cursor precision lost by ordinary JS Date serialization.
export class ExactCursorDate extends Date {
 constructor(private readonly wire:string){super(wire);if(!Number.isFinite(this.getTime()))throw new Error('Invalid job cursor');}
 override toISOString(){return this.wire;}
}
export async function searchJobs(basePath:string, filters:JobFilters={}, cursor?:JobCursor|null, fetchApi?:typeof fetch, signal?:AbortSignal):Promise<JobPage> {
 const api=new PublicJobsApi(new Configuration({basePath,fetchApi,credentials:'omit'}));
 const request:SearchPublicJobsRequest={...filters,...(cursor?{beforeId:cursor.id,beforePublishedAt:new ExactCursorDate(cursor.publishedAt)}:{})};
 const response=await api.searchPublicJobsRaw(request,{signal,cache:'no-store'});
 // Read cursor from raw JSON: generated DTO converts its timestamp into a JS Date.
 const wire=await response.raw.clone().json() as {next:JobCursor|null};
 const page=await response.value();
 if(wire.next!==null&&(!wire.next||typeof wire.next.id!=='string'||typeof wire.next.publishedAt!=='string'))throw new Error('Invalid job cursor');
 return {items:page.items,next:wire.next};
}

export async function readJob(basePath:string,id:string,signal?:AbortSignal){
 const api=new PublicJobsApi(new Configuration({basePath,credentials:'omit'}));
 return api.readPublicJob({id},{signal,cache:'no-store'});
}
