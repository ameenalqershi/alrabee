import {Configuration,CandidateProfileApi,CandidateCvsApi,type ProfileResponse,type UpdateProfileRequest,type CvMetadata,type ExperienceEntry,type EducationEntry,type CandidatePreferences} from '@alrabee/api-client';
import {verifyCandidate} from './web-account';
import {mutationToken,listCvs} from './web-application';
import {validId} from './candidate-actions';
import type {Identity} from './candidate-collections';
const config=()=>new Configuration({basePath:'',credentials:'same-origin'});
export const dateText=(d?:Date|null)=>d&&Number.isFinite(d.getTime())?d.toISOString().slice(0,10):'';
export const today=()=>new Date().toISOString().slice(0,10);
export function parseDate(s:string){
 if(!/^\d{4}-\d{2}-\d{2}$/.test(s)||s<'1900-01-01'||s>today())throw Error('Invalid date');
 const d=new Date(s+'T00:00:00Z');if(dateText(d)!==s)throw Error('Invalid date');return d;
}
const validText=(s:string|null|undefined,n:number,required=false,multi=false)=>(!required||!!s?.trim())&&(s==null||s.length<=n&&!/\p{Cc}/u.test(multi?s.replace(/[\r\n\t]/g,''):s));
const dates=(s:Date,e?:Date|null)=>!!dateText(s)&&dateText(s)>='1900-01-01'&&dateText(s)<=today()&&(!e||!!dateText(e)&&dateText(e)>=dateText(s)&&dateText(e)<=today());
export const validExperience=(x:ExperienceEntry)=>validText(x.title,160,true)&&validText(x.employer,160,true)&&validText(x.description,2000,false,true)&&dates(x.start,x.end);
export const validEducation=(x:EducationEntry)=>validText(x.institution,160,true)&&validText(x.qualification,160,true)&&dates(x.start,x.end);
export const validPreferences=(p:CandidatePreferences)=>validText(p.desiredTitle,160)&&validText(p.desiredCity,120)&&(p.employmentType==null||['FullTime','PartTime','Contract','Internship','Temporary'].includes(p.employmentType))&&(p.workMode==null||['OnSite','Remote','Hybrid'].includes(p.workMode));
export const validSkills=(s:string[])=>s.length<=50&&s.every(x=>validText(x,80,true))&&new Set(s.map(x=>x.trim().toUpperCase())).size===s.length;
type Patch=Pick<UpdateProfileRequest,'experience'>|Pick<UpdateProfileRequest,'education'>|Pick<UpdateProfileRequest,'skills'|'preferences'>;
export async function saveSection(identity:Identity,original:ProfileResponse,patch:Patch){
 if(!Number.isSafeInteger(original.version)||original.version<0)throw Error('Invalid version');
 const input:UpdateProfileRequest={version:original.version,headline:original.headline??null,summary:original.summary??null,city:original.city??null,experience:original.experience.map(x=>({...x,end:x.end??null,description:x.description??null})),education:original.education.map(x=>({...x,end:x.end??null})),skills:original.skills,preferences:original.preferences,...patch};
 if(!input.experience||input.experience.length>30||!input.experience.every(validExperience)||!input.education||input.education.length>20||!input.education.every(validEducation)||!input.skills||!validSkills(input.skills)||!input.preferences||!validPreferences(input.preferences))throw Error('Invalid profile');
 input.experience=input.experience.map(x=>({...x,end:x.end??null,description:x.description??null}));
 input.education=input.education.map(x=>({...x,end:x.end??null}));
 const token=await mutationToken(identity.userId,identity.sessionId);
 const r=await new CandidateProfileApi(config()).updateWebCandidateProfile({xCSRFTOKEN:token,updateProfileRequest:input});
 await verifyCandidate(identity);
 if(r.version!==original.version+1||!Array.isArray(r.experience)||!Array.isArray(r.education)||!Array.isArray(r.skills)||!r.preferences)throw Error('Invalid receipt');
 return r;
}
const cvName=(name:string)=>name.length>4&&name.length<=120&&name.toLowerCase().endsWith('.pdf')&&!!name.slice(0,-4).trim()&&!/[\p{Cc}\p{Cf}/\\:"]/u.test(name);
const validCv=(x:CvMetadata)=>validId(x.id)&&cvName(x.name)&&Number.isSafeInteger(x.sizeBytes)&&x.sizeBytes>=8&&x.sizeBytes<=5242880&&['Clean','Quarantined','Rejected'].includes(x.status)&&Number.isFinite(x.createdAt?.getTime());
export async function ownedCvs(identity:Identity,signal?:AbortSignal){
 const rows=await listCvs(identity.userId,signal,identity.sessionId);
 if(rows.length>10||!rows.every(validCv)||new Set(rows.map(x=>x.id)).size!==rows.length)throw Error('Invalid CV list');return rows;
}
export async function writeCv(identity:Identity,file:File,previous?:CvMetadata){
 if(!cvName(file.name)||file.size<8||file.size>5242880||await file.slice(0,5).text()!=='%PDF-'||previous&&!validCv(previous))throw Error('Invalid PDF');
 const token=await mutationToken(identity.userId,identity.sessionId),api=new CandidateCvsApi(config());
 const request={xCSRFTOKEN:token,xFileName:encodeURIComponent(file.name),body:new Blob([file],{type:'application/pdf'})};
 const r=previous?await api.replaceWebCandidateCv({id:previous.id,...request}):await api.uploadWebCandidateCv(request);
 await verifyCandidate(identity);
 if(!validCv(r)||r.name!==file.name||r.sizeBytes!==file.size||previous&&(r.id===previous.id||r.status!=='Clean'))throw Error('Invalid CV receipt');return r;
}
export async function removeCv(identity:Identity,cv:CvMetadata){
 if(!validCv(cv))throw Error('Invalid CV');
 const token=await mutationToken(identity.userId,identity.sessionId);
 const r=await new CandidateCvsApi(config()).deleteWebCandidateCvRaw({id:cv.id,xCSRFTOKEN:token});await verifyCandidate(identity);if(r.raw.status!==204)throw Error('Invalid delete receipt');
}
export async function scanCv(identity:Identity,cv:CvMetadata){
 if(!validCv(cv)||cv.status!=='Quarantined')throw Error('Invalid scan');
 const token=await mutationToken(identity.userId,identity.sessionId);
 const r=await new CandidateCvsApi(config()).rescanWebCandidateCv({id:cv.id,xCSRFTOKEN:token});await verifyCandidate(identity);if(!validCv(r)||r.id!==cv.id||r.name!==cv.name||r.sizeBytes!==cv.sizeBytes)throw Error('Invalid scan receipt');return r;
}
export async function downloadCv(identity:Identity,cv:CvMetadata){
 if(!validCv(cv)||cv.status!=='Clean')throw Error('Invalid download');
 await verifyCandidate(identity);const blob=await new CandidateCvsApi(config()).downloadWebCandidateCv({id:cv.id},{cache:'no-store'});await verifyCandidate(identity);
 if(blob.type!=='application/pdf'||blob.size!==cv.sizeBytes||await blob.slice(0,5).text()!=='%PDF-')throw Error('Invalid download');return blob;
}
