import {CandidateApplicationsApi,Configuration,SavedJobsApi,type CandidateApplicationItem,type SavedJobItem} from '@alrabee/api-client';
import {currentSession,mutationToken} from './web-application';
import {ExactCursorDate} from './public-jobs';
export type Identity={userId:string;sessionId:string};
export type AppCursor={id:string;createdAt:string};
export type SavedCursor={jobId:string;savedAt:string};
const config=()=>new Configuration({basePath:'',credentials:'same-origin'});
async function verify(identity:Identity,signal?:AbortSignal){
 const s=await currentSession(signal);
 if(s.accountKind!=='Candidate'||s.userId!==identity.userId||s.sessionId!==identity.sessionId)throw new Error('Session changed');
}
function cursor<T>(raw:unknown,keys:[string,string]):T|null{
 if(raw===null)return null;
 if(!raw||typeof raw!=='object')throw new Error('Invalid cursor');
 const r=raw as Record<string,unknown>;
 if(typeof r[keys[0]]!=='string'||!r[keys[0]]||typeof r[keys[1]]!=='string'||!Number.isFinite(Date.parse(r[keys[1]] as string)))throw new Error('Invalid cursor');
 return raw as T;
}
export async function listApplications(identity:Identity,next:AppCursor|null,signal?:AbortSignal):Promise<{items:CandidateApplicationItem[];next:AppCursor|null}>{
 await verify(identity,signal);
 const response=await new CandidateApplicationsApi(config()).listWebCandidateApplicationsRaw({limit:20,...(next?{beforeId:next.id,beforeCreatedAt:new ExactCursorDate(next.createdAt)}:{})},{signal,cache:'no-store'});
 const wire=await response.raw.clone().json(),data=await response.value();
 await verify(identity,signal);
 return {items:data.items,next:cursor<AppCursor>(wire.next,['id','createdAt'])};
}
export async function listSavedJobs(identity:Identity,next:SavedCursor|null,signal?:AbortSignal):Promise<{items:SavedJobItem[];next:SavedCursor|null}>{
 await verify(identity,signal);
 const response=await new SavedJobsApi(config()).listWebSavedJobsRaw({limit:20,...(next?{beforeJobId:next.jobId,beforeSavedAt:new ExactCursorDate(next.savedAt)}:{})},{signal,cache:'no-store'});
 const wire=await response.raw.clone().json(),data=await response.value();
 await verify(identity,signal);
 return {items:data.items,next:cursor<SavedCursor>(wire.next,['jobId','savedAt'])};
}
export async function removeSavedJob(identity:Identity,id:string){
 const token=await mutationToken(identity.userId,identity.sessionId);
 await new SavedJobsApi(config()).removeWebSavedJob({id,xCSRFTOKEN:token});
}
export const statusLabels:Record<CandidateApplicationItem['status'],string>={Submitted:'تم استلام الطلب',Review:'قيد المراجعة',Interview:'دعوة للمقابلة',Accepted:'تم القبول',Rejected:'تم الرفض',Withdrawn:'تم سحب الطلب'};
