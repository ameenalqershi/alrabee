import {Configuration,EmployerOrganizationsApi,StaffingMessagesApi,NotificationsApi,type OrganizationInput,type OrganizationSnapshot,type StaffingMessage} from '@alrabee/api-client';
import {verify,employerToken,isStaffingId} from './employer-staffing';
import type {Identity} from './candidate-collections';
const config=()=>new Configuration({basePath:'',credentials:'same-origin'});
const options=(signal?:AbortSignal)=>({signal,cache:'no-store' as const});
const text=(s:string,n:number)=>!!s.trim()&&s.length<=n&&!/[\p{Cc}\p{Cf}]/u.test(s);
export async function organizations(identity:Identity,signal?:AbortSignal){
 await verify(identity,signal);const items=await new EmployerOrganizationsApi(config()).listWebEmployerOrganizations(options(signal));await verify(identity,signal);
 if(items.some(x=>!isStaffingId(x.id)||!Number.isSafeInteger(x.version)||x.version<1||!['Pending','Verified','Suspended'].includes(x.status))||new Set(items.map(x=>x.id)).size!==items.length)throw Error('Invalid organizations');
 return items;
}
export function validOrganization(x:OrganizationInput){
 let url=true;if(x.website){try{const u=new URL(x.website);url=u.protocol==='https:'&&!!u.hostname&&!u.username&&!u.password&&text(x.website,500);}catch{url=false;}}
 return text(x.name,200)&&text(x.city,120)&&text(x.contactEmail,254)&&/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(x.contactEmail)&&/^\+[1-9][0-9]{6,14}$/.test(x.contactPhone)&&url;
}
export async function saveOrganization(identity:Identity,input:OrganizationInput,original?:OrganizationSnapshot){
 if(!validOrganization(input)||original?.status==='Suspended'||(original&&(!isStaffingId(original.id)||!Number.isSafeInteger(original.version))))throw Error('Invalid organization');
 const token=await employerToken(identity),api=new EmployerOrganizationsApi(config());
 const result=original?await api.updateWebEmployerOrganization({id:original.id,xCSRFTOKEN:token,organizationUpdate:{...input,version:original.version}}):await api.createWebEmployerOrganization({xCSRFTOKEN:token,organizationInput:input});
 await verify(identity);
 if(!isStaffingId(result.id)||result.status!=='Pending'||result.name!==input.name||(original?(result.id!==original.id||result.version!==original.version+1):result.version!==1))throw Error('Invalid receipt');
 return result;
}
function validMessage(m:StaffingMessage,id:string){return isStaffingId(m.id)&&m.requestId===id&&['Staff','Employer'].includes(m.senderRole)&&typeof m.body==='string'&&Number.isFinite(m.createdAt?.getTime());}
export async function readMessages(identity:Identity,id:string,after:string|null,signal?:AbortSignal){
 if(!isStaffingId(id))throw Error('Invalid id');await verify(identity,signal);
 const result=await new StaffingMessagesApi(config()).readWebEmployerMessages({id,after:after??undefined,limit:50},options(signal));await verify(identity,signal);
 if(result.items.length>50||result.items.some(m=>!validMessage(m,id))||new Set(result.items.map(m=>m.id)).size!==result.items.length||(result.next!==null&&(!isStaffingId(result.next)||result.next===after||result.next!==result.items.at(-1)?.id)))throw Error('Invalid message page');
 return result;
}
export async function sendMessage(identity:Identity,id:string,body:string,key:string){
 if(!isStaffingId(id)||!isStaffingId(key)||!text(body.replace(/[\r\n\t]/g,' '),2000))throw Error('Invalid message');
 const token=await employerToken(identity);const m=await new StaffingMessagesApi(config()).sendWebEmployerMessage({id,xCSRFTOKEN:token,staffingMessageInput:{id:key,body}});await verify(identity);
 if(!validMessage(m,id)||m.id!==key||m.senderRole!=='Employer'||m.body!==body)throw Error('Invalid message receipt');
 return m;
}
type Cursor={createdAt:string;id:string};
export type Notice={id:string;type:string;body:string;applicationId:string|null;createdAt:string;readAt:string|null};
export async function readNotices(identity:Identity,before:Cursor|null,signal?:AbortSignal){
 await verify(identity,signal);
 const query=new URLSearchParams({limit:'50'});if(before){query.set('before',before.createdAt);query.set('beforeId',before.id);}
 // Preserve the exact server timestamp (sub-millisecond precision) for the composite cursor.
 const response=await fetch('/api/v1/web/notifications?'+query,{credentials:'same-origin',cache:'no-store',signal});
 if(!response.ok)throw Error('Notifications unavailable');
 const page=await response.json() as {items:Notice[];next:Cursor|null;unreadCount:number};
 await verify(identity,signal);
 if(!Array.isArray(page.items)||page.items.length>50||page.items.some(n=>!isStaffingId(n.id)||typeof n.body!=='string'||typeof n.type!=='string'||!Number.isFinite(Date.parse(n.createdAt)))||new Set(page.items.map(n=>n.id)).size!==page.items.length||!Number.isSafeInteger(page.unreadCount)||page.unreadCount<0||(page.next&&(!isStaffingId(page.next.id)||!Number.isFinite(Date.parse(page.next.createdAt))||page.next.id!==page.items.at(-1)?.id||page.next.createdAt!==page.items.at(-1)?.createdAt||page.next.id===before?.id)))throw Error('Invalid notification page');
 return page;
}
export async function markNotice(identity:Identity,n:Notice){
 if(!isStaffingId(n.id)||!n.type.startsWith('Staffing.')||n.applicationId!==null)throw Error('Invalid notice');
 const token=await employerToken(identity);await new NotificationsApi(config()).markWebNotification({id:n.id,xCSRFTOKEN:token,notificationReadInput:{read:true}});await verify(identity);
}
