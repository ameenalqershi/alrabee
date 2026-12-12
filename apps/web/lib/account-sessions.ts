import {Configuration,WebSessionsApi,type SessionResponse} from '@alrabee/api-client';
import {currentSession,httpStatus} from './web-application';
const api=()=>new WebSessionsApi(new Configuration({basePath:'',credentials:'same-origin'}));
async function verify(expected:SessionResponse,signal?:AbortSignal){
 const current=await currentSession(signal);
 if(current.userId!==expected.userId||current.sessionId!==expected.sessionId||current.accountKind!==expected.accountKind)throw Error('Session changed');
 return current;
}
export async function readSessions(expected:SessionResponse,signal?:AbortSignal){
 await verify(expected,signal);
 const sessions=await api().listWebSessions({signal,cache:'no-store'});
 await verify(expected,signal);
 if(sessions.some(s=>s.userId!==expected.userId||s.accountKind!==expected.accountKind))throw Error('Unexpected account sessions');
 return sessions;
}
async function csrf(expected:SessionResponse){
 await verify(expected);
 const {requestToken}=await api().getWebSessionCsrf({cache:'no-store'});
 await verify(expected);
 return requestToken;
}
export async function endOtherSession(expected:SessionResponse,sessionId:string){
 if(sessionId===expected.sessionId)throw Error('Use logout for current session');
 const sessions=await readSessions(expected);
 if(!sessions.some(s=>s.sessionId===sessionId))return;
 const token=await csrf(expected);
 try{await api().revokeWebSession({sessionId,xCSRFTOKEN:token});}
 catch(e){if(httpStatus(e)!==404)throw e;}
 await verify(expected);
}
export async function endOtherSessions(expected:SessionResponse){
 const sessions=await readSessions(expected);
 for(const item of sessions)if(item.sessionId!==expected.sessionId)await endOtherSession(expected,item.sessionId);
}
export async function signOut(expected:SessionResponse){
 const token=await csrf(expected);
 await api().logoutWebSession({xCSRFTOKEN:token});
}
