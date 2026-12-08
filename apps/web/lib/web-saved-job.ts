import {Configuration, SavedJobsApi, WebSessionsApi} from '@alrabee/api-client';
// Protected browser endpoints must use the same HTTPS origin, cookies and fresh CSRF token.
export async function saveWebJob(id:string){
 const config=new Configuration({basePath:'',credentials:'same-origin'});
 const sessions=new WebSessionsApi(config),saved=new SavedJobsApi(config);
 const {requestToken}=await sessions.getWebSessionCsrf({cache:'no-store'});
 await saved.saveWebJob({id,xCSRFTOKEN:requestToken});
}
