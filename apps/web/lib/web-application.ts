import {cvUploadTransport,type UploadProgress} from './cv-upload-transport';
import {ApplicationsApi,CandidateCvsApi,Configuration,WebSessionsApi,type SubmissionInput} from '@alrabee/api-client';
const config=()=>new Configuration({basePath:'',credentials:'same-origin'});
export function httpStatus(error:unknown):number|undefined{
 if(typeof error!=='object'||error===null||!('response' in error))return;
 const r=error.response;return typeof r==='object'&&r!==null&&'status' in r&&typeof r.status==='number'?r.status:undefined;
}
export const currentSession=(signal?:AbortSignal)=>new WebSessionsApi(config()).getCurrentWebSession({signal,cache:'no-store'});
export async function listCvs(userId:string,signal?:AbortSignal,sessionId?:string){
 const s=await currentSession(signal);if(s.accountKind!=='Candidate'||s.userId!==userId||(sessionId&&s.sessionId!==sessionId))throw new Error('Session changed');
 const result=await new CandidateCvsApi(config()).listWebCandidateCvs({signal,cache:'no-store'});
 const after=await currentSession(signal);if(after.accountKind!=='Candidate'||after.userId!==s.userId||after.sessionId!==s.sessionId)throw new Error('Session changed');
 return result;
}
export async function mutationToken(userId:string,sessionId?:string){
 const s=await currentSession();if(s.accountKind!=='Candidate'||s.userId!==userId||(sessionId&&s.sessionId!==sessionId))throw new Error('Session changed');
 const token=(await new WebSessionsApi(config()).getWebSessionCsrf({cache:'no-store'})).requestToken;
 const fresh=await currentSession();if(fresh.userId!==s.userId||fresh.sessionId!==s.sessionId||fresh.accountKind!=='Candidate')throw new Error('Session changed');
 return token;
}
export async function uploadCv(userId:string,file:File,sessionId?:string,onProgress?:(progress:UploadProgress)=>void){
 if(file.name.length<=4||file.name.length>120||!file.name.toLowerCase().endsWith('.pdf')||/[\p{Cc}\p{Cf}/\\:"]/u.test(file.name)||!file.name.slice(0,-4).trim()||file.size<8||file.size>5*1024*1024||await file.slice(0,5).text()!=='%PDF-')throw new Error('Invalid PDF');
 const token=await mutationToken(userId,sessionId);
 return new CandidateCvsApi(new Configuration({basePath:'',credentials:'same-origin',fetchApi:onProgress?cvUploadTransport(onProgress):undefined})).uploadWebCandidateCv({xCSRFTOKEN:token,xFileName:encodeURIComponent(file.name),body:new Blob([file],{type:'application/pdf'})});
}
export async function submitApplication(userId:string,id:string,documentId:string,coverLetter:string,consent:boolean,sessionId?:string){
 if(!consent||!documentId||coverLetter.length>8000)throw new Error('Invalid submission');
 const input:SubmissionInput={documentId,coverLetter:coverLetter.trim()||null,consentVersion:'cv-sharing-v1'};
 const token=await mutationToken(userId,sessionId);
 const receipt=await new ApplicationsApi(config()).submitWebApplication({id,xCSRFTOKEN:token,submissionInput:input});
 if(!receipt||receipt.jobId!==id||typeof receipt.id!=='string'||!receipt.id||!Number.isFinite(receipt.submittedAt?.getTime()))throw new Error('Invalid receipt');
 return receipt;
}
export async function rescanCv(userId:string,id:string,sessionId:string){
 const token=await mutationToken(userId,sessionId);
 const result=await new CandidateCvsApi(config()).rescanWebCandidateCv({id,xCSRFTOKEN:token});
 if(result.id!==id)throw new Error('Unexpected scan receipt');
 return result;
}
