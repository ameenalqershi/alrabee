import {Configuration,CandidateApplicationsApi,InterviewsApi,ReportsApi,type ApplicationState,type InterviewItem,type ReportSubmitInput} from '@alrabee/api-client';
import {verifyCandidate} from './web-account';
import {mutationToken} from './web-application';
import {statusLabels,type Identity} from './candidate-collections';
const config=()=>new Configuration({basePath:'',credentials:'same-origin'});
const opts=(signal?:AbortSignal)=>({signal,cache:'no-store' as const});
export const validId=(v:string)=>/^[0-9a-f]{8}-(?:[0-9a-f]{4}-){3}[0-9a-f]{12}$/i.test(v)&&v!=='00000000-0000-0000-0000-000000000000';
const revision=(n:number)=>Number.isSafeInteger(n)&&n>=0;
const validDate=(d:Date)=>Number.isFinite(d?.getTime());
const validState=(s:ApplicationState,id:string)=>s.id===id&&validId(s.jobId)&&Object.hasOwn(statusLabels,s.status)&&revision(s.revision)&&validDate(s.createdAt)&&validDate(s.updatedAt);
export const canWithdraw=(s:ApplicationState)=>['Submitted','Review','Interview'].includes(s.status);
export async function readApplication(identity:Identity,id:string,signal?:AbortSignal){
 if(!validId(id))throw Error('Invalid id');await verifyCandidate(identity,signal);
 const a=await new CandidateApplicationsApi(config()).readWebCandidateApplication({id},opts(signal));
 await verifyCandidate(identity,signal);if(!validState(a,id))throw Error('Invalid application');return a;
}
export async function readHistory(identity:Identity,id:string,signal?:AbortSignal){
 if(!validId(id))throw Error('Invalid id');await verifyCandidate(identity,signal);
 const rows=await new CandidateApplicationsApi(config()).historyWebCandidateApplication({id},opts(signal));await verifyCandidate(identity,signal);
 if(rows.some(x=>!Object.hasOwn(statusLabels,x.toStatus)||!validDate(x.occurredAt)||(x.revision!=null&&!revision(x.revision))))throw Error('Invalid history');return rows;
}
export async function withdraw(identity:Identity,a:ApplicationState){
 if(!validState(a,a.id)||!canWithdraw(a))throw Error('Invalid state');
 const token=await mutationToken(identity.userId,identity.sessionId);
 const x=await new CandidateApplicationsApi(config()).withdrawWebCandidateApplication({id:a.id,xCSRFTOKEN:token,applicationWithdrawInput:{revision:a.revision}});
 await verifyCandidate(identity);if(!validState(x,a.id)||x.jobId!==a.jobId||x.status!=='Withdrawn'||x.revision!==a.revision+1)throw Error('Invalid receipt');return x;
}
const interviewStatuses=['Invited','Confirmed','Declined','Cancelled','Completed'];
function validInterview(i:InterviewItem,id:string){
 try{new Intl.DateTimeFormat('ar',{timeZone:i.timeZone});}catch{return false;}
 return validId(i.id)&&i.applicationId===id&&validDate(i.startsAt)&&validDate(i.createdAt)&&revision(i.revision)&&interviewStatuses.includes(i.status)&&['InPerson','Remote'].includes(i.mode)&&Number.isInteger(i.durationMinutes)&&i.durationMinutes>=15&&i.durationMinutes<=180&&typeof i.instructions==='string';
}
export async function readInterviews(identity:Identity,id:string,signal?:AbortSignal){
 if(!validId(id))throw Error('Invalid id');await verifyCandidate(identity,signal);
 const items=await new InterviewsApi(config()).readWebCandidateInterviews({id},opts(signal));await verifyCandidate(identity,signal);
 if(items.some(x=>!validInterview(x,id))||new Set(items.map(x=>x.id)).size!==items.length)throw Error('Invalid interviews');return items;
}
export function canRespond(a:ApplicationState,i:InterviewItem,command:'Confirm'|'Decline'){
 return a.status==='Interview'&&validInterview(i,a.id)&&i.startsAt.getTime()>Date.now()&&(i.status==='Invited'||command==='Decline'&&i.status==='Confirmed');
}
export async function respond(identity:Identity,a:ApplicationState,i:InterviewItem,command:'Confirm'|'Decline'){
 if(!canRespond(a,i,command))throw Error('Invalid transition');
 const token=await mutationToken(identity.userId,identity.sessionId);
 const x=await new InterviewsApi(config()).respondWebInterview({id:a.id,interview:i.id,xCSRFTOKEN:token,interviewChangeInput:{revision:i.revision,command}});
 await verifyCandidate(identity);if(!validInterview(x,a.id)||x.id!==i.id||x.revision!==i.revision+1||x.status!==(command==='Confirm'?'Confirmed':'Declined'))throw Error('Invalid receipt');return x;
}
export async function submitReport(identity:Identity,job:string,input:ReportSubmitInput){
 if(!validId(job)||!validId(input.reportId)||!['Misleading','Fraud','Inappropriate','Other'].includes(input.category)||!input.description.trim()||input.description.length>2000||/[\p{Cc}\p{Cf}]/u.test(input.description.replace(/[\r\n\t]/g,'')))throw Error('Invalid report');
 const token=await mutationToken(identity.userId,identity.sessionId);
 const r=await new ReportsApi(config()).submitWebJobReport({job,xCSRFTOKEN:token,reportSubmitInput:input});await verifyCandidate(identity);
 if(r.id!==input.reportId||r.jobId!==job||!['Submitted','Review','Resolved','Dismissed'].includes(r.status)||!validDate(r.createdAt))throw Error('Invalid receipt');return r;
}
