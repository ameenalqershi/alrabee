import {ApplicationsApi,CandidateCvsApi,Configuration,WebSessionsApi,type SubmissionInput} from '@alrabee/api-client';
const config=()=>new Configuration({basePath:'',credentials:'same-origin'});
export function httpStatus(error:unknown):number|undefined{
 if(typeof error!=='object'||error===null||!('response' in error))return;
 const r=error.response;return typeof r==='object'&&r!==null&&'status' in r&&typeof r.status==='number'?r.status:undefined;
}
export const currentSession=(signal?:AbortSignal)=>new WebSessionsApi(config()).getCurrentWebSession({signal,cache:'no-store'});
export async function listCvs(userId:string,signal?:AbortSignal){
 const s=await currentSession(signal);if(s.accountKind!=='Candidate'||s.userId!==userId)throw new Error('Session changed');
 return new CandidateCvsApi(config()).listWebCandidateCvs({signal,cache:'no-store'});
}
async function mutationToken(userId:string){
 const s=await currentSession();if(s.accountKind!=='Candidate'||s.userId!==userId)throw new Error('Session changed');
 return (await new WebSessionsApi(config()).getWebSessionCsrf({cache:'no-store'})).requestToken;
}
export async function uploadCv(userId:string,file:File){
 if(file.name.length<=4||file.name.length>120||!file.name.toLowerCase().endsWith('.pdf')||/[\p{Cc}\p{Cf}/\\:"]/u.test(file.name)||!file.name.slice(0,-4).trim()||file.size<8||file.size>5*1024*1024||await file.slice(0,5).text()!=='%PDF-')throw new Error('Invalid PDF');
 const token=await mutationToken(userId);
 return new CandidateCvsApi(config()).uploadWebCandidateCv({xCSRFTOKEN:token,xFileName:encodeURIComponent(file.name),body:new Blob([file],{type:'application/pdf'})});
}
export async function submitApplication(userId:string,id:string,documentId:string,coverLetter:string,consent:boolean){
 if(!consent||!documentId||coverLetter.length>8000)throw new Error('Invalid submission');
 const input:SubmissionInput={documentId,coverLetter:coverLetter.trim()||null,consentVersion:'cv-sharing-v1'};
 const token=await mutationToken(userId);
 const receipt=await new ApplicationsApi(config()).submitWebApplication({id,xCSRFTOKEN:token,submissionInput:input});
 if(!receipt||receipt.jobId!==id||!receipt.id||!Number.isFinite(receipt.submittedAt.getTime()))throw new Error('Invalid receipt');
 return receipt;
}
