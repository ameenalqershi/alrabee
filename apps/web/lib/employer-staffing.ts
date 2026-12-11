import {Configuration,EmployerStaffingApi,type StaffingSnapshot} from '@alrabee/api-client';
import {currentSession} from './web-application';
import type {Identity} from './candidate-collections';
const api=()=>new EmployerStaffingApi(new Configuration({basePath:'',credentials:'same-origin'}));
async function verify(identity:Identity,signal?:AbortSignal){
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
