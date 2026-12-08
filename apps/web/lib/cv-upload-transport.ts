// The generated SDK still owns path, headers, serialization and response decoding.
// Use XMLHttpRequest only for its upload progress events (Fetch has no such API).
export type UploadProgress = {loaded:number;total:number|null};
export function cvUploadTransport(onProgress:(progress:UploadProgress)=>void):typeof fetch {
 return (input,init)=>new Promise<Response>((resolve,reject)=>{
  const url=new URL(String(input),window.location.origin);
  if(url.origin!==window.location.origin||url.pathname!=='/api/v1/web/candidate/cvs'||init?.method?.toUpperCase()!=='POST'||!(init.body instanceof Blob)){
   reject(new Error('Unexpected CV upload request'));return;
  }
  const xhr=new XMLHttpRequest(),signal=init.signal;
  if(signal?.aborted){reject(new DOMException('Aborted','AbortError'));return;}
  const abort=()=>xhr.abort();
  const cleanup=()=>signal?.removeEventListener('abort',abort);
  xhr.open('POST',url.href);
  xhr.timeout=120000;
  new Headers(init.headers).forEach((value,key)=>xhr.setRequestHeader(key,value));
  xhr.upload.onprogress=e=>onProgress({loaded:e.loaded,total:e.lengthComputable&&e.total>0?e.total:null});
  xhr.onload=()=>{
   cleanup();
   if(xhr.responseURL&&new URL(xhr.responseURL).origin!==window.location.origin){reject(new Error('Unexpected upload redirect'));return;}
   const headers=new Headers();
   for(const line of xhr.getAllResponseHeaders().trim().split(/[\r\n]+/)){const i=line.indexOf(':');if(i>0)headers.append(line.slice(0,i),line.slice(i+1).trim());}
   try{resolve(new Response([204,205,304].includes(xhr.status)?null:xhr.responseText,{status:xhr.status,statusText:xhr.statusText,headers}));}catch(e){reject(e);}
  };
  xhr.onerror=()=>{cleanup();reject(new TypeError('CV upload network failure'));};
  xhr.ontimeout=()=>{cleanup();reject(new Error('CV upload timed out'));};
  xhr.onabort=()=>{cleanup();reject(new DOMException('Aborted','AbortError'));};
  signal?.addEventListener('abort',abort,{once:true});
  try{xhr.send(init.body);}catch(e){cleanup();reject(e);}
 });
}
