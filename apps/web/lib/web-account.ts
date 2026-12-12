import {AccountsApi,WebSessionsApi,CandidateProfileApi,Configuration,type ProfileResponse,type UpdateProfileRequest} from '@alrabee/api-client';
import {currentSession,mutationToken} from './web-application';
import type {Identity} from './candidate-collections';
const same=()=>new Configuration({basePath:'',credentials:'same-origin'});
const publicApi=()=>new AccountsApi(new Configuration({basePath:'',credentials:'omit'}));
export function validPassword(p:string){return p.length>=12&&p.length<=128&&!!p.trim()&&!/\p{Cc}/u.test(p);}
export function validEmail(email:string){return email.length<=254&&/^[\x21-\x7e]+$/.test(email)&&/^[^@]+@[^@]+$/.test(email)&&email.split('@')[0].length<=64;}
export async function login(email:string,password:string){
 const api=new WebSessionsApi(same());
 const {requestToken}=await api.getWebSessionCsrf({cache:'no-store'});
 const result=await api.loginWebSession({xCSRFTOKEN:requestToken,loginRequest:{email,password}});
 const confirmed=await currentSession();
 if(!result.userId||!result.sessionId||confirmed.userId!==result.userId||confirmed.sessionId!==result.sessionId||confirmed.accountKind!==result.accountKind)throw Error('Session not established');
 return confirmed;
}
export async function register(displayName:string,email:string,password:string,accountKind:string,phoneNumber:string){
 if((phoneNumber!==''&&!/^\+?[0-9]{7,15}$/.test(phoneNumber))||!['Candidate','Employer'].includes(accountKind)||!displayName.trim()||displayName.length>160||/\p{Cc}/u.test(displayName)||!validEmail(email)||!validPassword(password))throw Error('Invalid registration fields');
 const response=await publicApi().registerAccountRaw({registerAccountRequest:{displayName:displayName.trim(),email,password,accountKind:accountKind as 'Candidate'|'Employer',...(phoneNumber?{phoneNumber}:{})}});
 if(response.raw.status!==202)throw Error('Unexpected registration response');
}
export async function confirmEmail(token:string,password:string){
 if(!token.trim()||!validPassword(password))throw Error('Invalid confirmation');
 const response=await publicApi().confirmEmailRaw({confirmEmailRequest:{token:token.trim(),password}});
 if(response.raw.status!==204)throw Error('Unexpected confirmation response');
}
export async function verifyCandidate(identity:Identity,signal?:AbortSignal){
 const s=await currentSession(signal);
 if(s.accountKind!=='Candidate'||s.userId!==identity.userId||s.sessionId!==identity.sessionId)throw Error('Session changed');
}
export async function readProfile(identity:Identity,signal?:AbortSignal){
 await verifyCandidate(identity,signal);
 const profile=await new CandidateProfileApi(same()).readWebCandidateProfile({signal,cache:'no-store'});
 await verifyCandidate(identity,signal);return profile;
}
export async function saveProfile(identity:Identity,original:ProfileResponse,headline:string,city:string,skills:string[],displayName?:string){
 if((displayName!==undefined&&(!displayName.trim()||displayName.trim().length>160||/\p{Cc}/u.test(displayName)))||headline.length>160||city.length>120||skills.length>50||skills.some(s=>!s.trim()||s.length>80||/\p{Cc}/u.test(s))||new Set(skills.map(s=>s.toUpperCase())).size!==skills.length)throw Error('Invalid profile');
 const request:UpdateProfileRequest={version:original.version,...(displayName!==undefined?{displayName:displayName.trim()}:{}),headline:headline.trim()||null,city:city.trim()||null,summary:original.summary??null,experience:original.experience.map(x=>({...x,end:x.end??null,description:x.description??null})),education:original.education.map(x=>({...x,end:x.end??null})),skills,preferences:original.preferences};
 const token=await mutationToken(identity.userId,identity.sessionId);
 const result=await new CandidateProfileApi(same()).updateWebCandidateProfile({xCSRFTOKEN:token,updateProfileRequest:request});
 await verifyCandidate(identity);
 if((displayName!==undefined&&typeof result.displayName!=='string')||!Number.isInteger(result.version)||result.version<=original.version)throw Error('Invalid profile revision');
 return result;
}
