import {Configuration,EmployerStaffingApi,EmployerOrganizationsApi,WebSessionsApi,type StaffingSnapshot,type StaffingSubmitInput,type StaffingActionInput,type StaffingDetailsInput} from '@alrabee/api-client';
import {currentSession} from './web-application';
import type {Identity} from './candidate-collections';
const api=()=>new EmployerStaffingApi(new Configuration({basePath:'',credentials:'same-origin'}));
export async function verify(identity:Identity,signal?:AbortSignal){
 const s=await currentSession(signal);
 if(s.accountKind!=='Employer'||s.userId!==identity.userId||s.sessionId!==identity.sessionId)throw new Error('Session changed');
}
export async function listStaffing(identity:Identity,after:string|null,signal?:AbortSignal){
 await verify(identity,signal);
 const items=await api().listWebEmployerStaffing(after?{after}:{},{signal,cache:'no-store'});
 await verify(identity,signal);
 if(items.length>50||items.some(x=>!x.id)||new Set(items.map(x=>x.id)).size!==items.length)throw new Error('Invalid page');
 const next=items.length===50?items[49].id:null;
 if(next&&next===after)throw new Error('Invalid cursor');
 return {items,next};
}
export async function readStaffing(identity:Identity,id:string,signal?:AbortSignal){
 await verify(identity,signal);
 const item=await api().readWebEmployerStaffing({id},{signal,cache:'no-store'});
 await verify(identity,signal);
 if(item.id!==id)throw new Error('Unexpected request');
 return item;
}
export const staffingStatus:Record<StaffingSnapshot['status'],string>={Submitted:'تم الاستلام',UnderReview:'قيد المراجعة',NeedsInformation:'مطلوب استكمال',Approved:'معتمد',Rejected:'مرفوض',CancellationRequested:'طلب إلغاء قيد المراجعة',Cancelled:'ملغى'};
const employment:Record<StaffingSnapshot['employmentType'],string>={FullTime:'دوام كامل',PartTime:'دوام جزئي',Contract:'عقد',Internship:'تدريب',Temporary:'مؤقت'};
export function staffingMeta(x:StaffingSnapshot){
 const mode=x.workMode==='Remote'?'عن بُعد':x.workMode==='Hybrid'?'هجين':x.workMode==='OnSite'?'حضوري':'';
 return ['عدد '+x.headcount,employment[x.employmentType],x.city,mode].filter(Boolean).join(' · ');
}


export const canCancel=(status:StaffingSnapshot['status'])=>['Submitted','UnderReview','NeedsInformation','Approved'].includes(status);
export const isStaffingId=(id:string)=>/^[0-9a-f]{8}-(?:[0-9a-f]{4}-){3}[0-9a-f]{12}$/i.test(id)&&id!=='00000000-0000-0000-0000-000000000000';
const config=()=>new Configuration({basePath:'',credentials:'same-origin'});
export async function employerOrganizations(identity:Identity,signal?:AbortSignal){
 await verify(identity,signal);
 const items=await new EmployerOrganizationsApi(config()).listWebEmployerOrganizations({signal,cache:'no-store'});
 await verify(identity,signal);
 return items.filter(x=>isStaffingId(x.id)&&(x.status==='Pending'||x.status==='Verified'));
}
export async function employerToken(identity:Identity){
 await verify(identity);
 const {requestToken}=await new WebSessionsApi(config()).getWebSessionCsrf({cache:'no-store'});
 await verify(identity);
 if(!requestToken)throw Error('Missing CSRF');
 return requestToken;
}
function validText(s:string,max:number,multiline=false){
 return !!s.trim()&&s.length<=max&&!/\p{Cf}/u.test(s)&&!(/\p{Cc}/u.test(multiline?s.replace(/[\r\n\t]/g,''):s));
}
export function validStaffingDetails(x:StaffingDetailsInput){
 return validText(x.title,200)&&Number.isInteger(x.headcount)&&x.headcount>=1&&x.headcount<=1000&&
 (validText(x.city,120)||(x.city===''&&x.workMode==='Remote'))&&
 ['FullTime','PartTime','Contract','Internship','Temporary'].includes(x.employmentType)&&
 (x.workMode==null||['Remote','Hybrid','OnSite'].includes(x.workMode))&&validText(x.requirements,16000,true);
}
export async function submitStaffing(identity:Identity,input:StaffingSubmitInput,key:string){
 if(!isStaffingId(input.organizationId)||!validStaffingDetails(input.details)||!isStaffingId(key))throw Error('Invalid submission');
 const token=await employerToken(identity);
 const response=await api().submitWebStaffingRaw({idempotencyKey:key,xCSRFTOKEN:token,staffingSubmitInput:input});
 const result=await response.value();
 await verify(identity);
 if(![200,201].includes(response.raw.status)||!isStaffingId(result.id)||result.organizationId!==input.organizationId||!Number.isSafeInteger(result.revision)||result.revision<0||!(result.status in staffingStatus))throw Error('Invalid receipt');
 return result;
}
export async function changeStaffing(identity:Identity,original:StaffingSnapshot,input:StaffingActionInput){
 const clarify=input.command==='Clarify';
 if(!isStaffingId(original.id)||!Number.isSafeInteger(input.revision)||input.revision!==original.revision||input.revision<0||!input.reason.trim()||input.reason.length>4000||/\p{Cc}/u.test(input.reason.replace(/[\r\n\t]/g,''))||
 (clarify?(original.status!=='NeedsInformation'||!input.details||!validStaffingDetails(input.details)):(input.command!=='RequestCancellation'||!canCancel(original.status)||input.details!==undefined)))throw Error('Invalid action');
 const token=await employerToken(identity);
 const result=await api().changeWebEmployerStaffing({id:original.id,xCSRFTOKEN:token,staffingActionInput:input});
 await verify(identity);
 if(result.id!==original.id||result.organizationId!==original.organizationId||result.revision!==original.revision+1||result.status!==(clarify?'Submitted':'CancellationRequested'))throw Error('Invalid action receipt');
 return result;
}
