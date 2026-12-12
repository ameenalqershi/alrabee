'use client';
import {useState,useRef,type FormEvent} from 'react';
import Link from 'next/link';
import {useQuery,useMutation,useQueryClient} from '@tanstack/react-query';
import {Button,Input} from '../primitives';
import {PublicHeader} from './header';
import {readJob,confidentialEmployer} from '../../lib/public-jobs';
import {currentSession,listCvs,uploadCv,rescanCv,submitApplication,httpStatus} from '../../lib/web-application';
import type {UploadProgress} from '../../lib/cv-upload-transport';
import styles from '../qualification/application-preview.module.css';
import form from './application.module.css';

const message=(error:unknown)=>({400:'تحقق من البيانات المدخلة.',401:'انتهت الجلسة. سجّل الدخول من جديد.',403:'هذه العملية متاحة للباحث المصرح له فقط.',404:'الوظيفة أو السيرة الذاتية غير متاحة.',409:'يوجد تعارض مع طلب سابق؛ راجع طلباتك.',429:'تجاوزت حد الطلبات. حاول لاحقاً.',503:'الخدمة غير متاحة مؤقتاً. أعد المحاولة بالبيانات نفسها.'}[httpStatus(error)??0]??'تعذر إتمام العملية. تحقق من الجلسة وأعد المحاولة.');
export function Application({id}:{id:string}){
 const valid=/^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i.test(id);
 const job=useQuery({queryKey:['public-job',id],enabled:valid,queryFn:({signal})=>readJob(process.env.NEXT_PUBLIC_API_BASE_URL??'',id,signal)});
 const session=useQuery({queryKey:['apply-session',id],queryFn:({signal})=>currentSession(signal),staleTime:0});
 const user=session.data?.accountKind==='Candidate'&&!session.isError?session.data.userId:undefined;
 const sessionId=user?session.data?.sessionId:undefined;
 return <ApplicationForm key={sessionId?user+':'+sessionId:'unverified'} id={id} valid={valid} job={job} session={session} user={user} sessionId={sessionId}/>;
}
function ApplicationForm({id,valid,job,session,user,sessionId}:{id:string;valid:boolean;job:ReturnType<typeof useQuery<Awaited<ReturnType<typeof readJob>>>>;session:ReturnType<typeof useQuery<Awaited<ReturnType<typeof currentSession>>>>;user:string|undefined;sessionId:string|undefined}){
 const cvs=useQuery({queryKey:['apply-cvs',user,sessionId,id],enabled:!!user,queryFn:({signal})=>listCvs(user!,signal,sessionId),staleTime:0,gcTime:0});
 const client=useQueryClient();
 const [doc,setDoc]=useState(''),[letter,setLetter]=useState(''),[consent,setConsent]=useState(false),[notice,setNotice]=useState(''),[file,setFile]=useState<File|null>(null);
 const [attempt,setAttempt]=useState<{user:string;doc:string;letter:string}|null>(null);
 const lock=useRef(false);
 const fileInput=useRef<HTMLInputElement>(null),uploadLock=useRef(false);
 const [progress,setProgress]=useState<UploadProgress|null>(null);
 const upload=useMutation({mutationFn:()=>uploadCv(user!,file!,sessionId,setProgress),onSuccess:async result=>{setFile(null);if(fileInput.current)fileInput.current.value='';setConsent(false);setDoc(result.status==='Clean'?result.id:'');setNotice(result.status==='Clean'?'السيرة جاهزة للتقديم':result.status==='Quarantined'?'السيرة قيد الفحص، لا يمكن التقديم بها الآن':'السيرة مرفوضة');await client.invalidateQueries({queryKey:['apply-cvs',user,sessionId,id]});},onError:e=>setNotice(message(e)),onSettled:()=>{uploadLock.current=false;setProgress(null);}});
 const rescan=useMutation({mutationFn:(cvId:string)=>rescanCv(user!,cvId,sessionId!),onSuccess:async result=>{setConsent(false);setNotice(result.status==='Clean'?'اجتازت السيرة الفحص':result.status==='Rejected'?'السيرة مرفوضة':'السيرة لا تزال قيد الفحص');await client.invalidateQueries({queryKey:['apply-cvs',user,sessionId,id]});},onError:e=>setNotice(message(e))});
 const submit=useMutation({mutationFn:(input:{user:string;doc:string;letter:string})=>submitApplication(input.user,id,input.doc,input.letter,true,sessionId),onError:e=>{setNotice(message(e));if([400,403,404,409].includes(httpStatus(e)??0)){setAttempt(null);setConsent(false);}},onSettled:()=>{lock.current=false;}});
 const selected=cvs.data?.find(v=>v.id===doc&&v.status==='Clean');
 const receipt=user&&sessionId&&!session.isError?submit.data:undefined;
 const authorized=!!user&&!!sessionId&&session.isSuccess&&!session.isError;
 function send(e:FormEvent){e.preventDefault();if(lock.current||!authorized||!user||!job.data||job.isError||!selected||cvs.isError||!consent||letter.length>8000||upload.isPending||rescan.isPending)return;
  const input={user,doc,letter:letter.trim()};if(attempt&&(attempt.user!==user||attempt.doc!==doc||attempt.letter!==input.letter))return;
  lock.current=true;setAttempt(input);setNotice('');submit.mutate(input);
 }
 return <div className={styles.page} data-figma-node={receipt&&receipt.jobId===id?'1:186':'1:159'}><PublicHeader/>
 {receipt&&receipt.jobId===id?<main className={styles.confirmation} data-figma-node="1:198"><div className={styles.success} aria-hidden="true">✓</div><h1>تم إرسال طلبك بنجاح</h1><p>يمكنك متابعة حالة طلبك من صفحة طلباتي.</p><div className={styles.actions}><Link className={form.accent} href="/candidate/applications">متابعة طلباتي</Link><Link className={form.primary} href="/jobs">العودة إلى الوظائف</Link></div></main>:
 <main className={styles.panel} data-figma-node="1:171"><h1>قدّم على الوظيفة</h1><p className={styles.subtitle}>{job.data?job.data.title+' · '+confidentialEmployer:'جارٍ التحقق من الوظيفة'}</p>
 {!valid||httpStatus(job.error)===404?<p role="status">هذه الوظيفة غير متاحة. <Link href="/jobs">العودة إلى الوظائف</Link></p>:job.isError?<div role="alert">تعذر تحميل الوظيفة <Button onClick={()=>job.refetch()}>إعادة المحاولة</Button></div>:job.isPending||session.isPending?<p role="status">جارٍ التحميل…</p>:!authorized?<div className={form.identity} role="status">{session.data?.accountKind==='Employer'?'التقديم متاح للباحثين عن عمل فقط.':httpStatus(session.error)===401?'سجّل الدخول بحساب الباحث عن عمل.':'تعذر التحقق من جلسة الباحث.'}<div><Link href="/login">تسجيل الدخول</Link> <Button onClick={()=>session.refetch()}>إعادة المحاولة</Button></div></div>:
 <form onSubmit={send} className={form.application}>
 <div className={form.identity}><strong>حساب الباحث عن عمل</strong><p>يتم التقديم باستخدام حسابك المصادق عليه. لا حاجة لإدخال الاسم والبريد ورقم الهاتف مرة أخرى.</p></div>
 <fieldset className={form.controls} disabled={submit.isPending||!!attempt||upload.isPending||rescan.isPending}>
 <div className={form.upload}><Input type="file" aria-label="رفع سيرة ذاتية PDF" accept=".pdf,application/pdf" onChange={e=>{fileInput.current=e.currentTarget;setFile(e.target.files?.[0]??null);setNotice('')}}/><Button disabled={!file||upload.isPending} onClick={()=>{if(uploadLock.current||!file||!authorized)return;uploadLock.current=true;setNotice('');setProgress(null);upload.mutate();}}>{upload.isPending?'جارٍ الرفع…':'رفع PDF'}</Button></div>
 {upload.isPending&&<div className={form.uploadProgress} role="status">{progress?.total?<><progress aria-label="تقدم نقل السيرة الذاتية" max={progress.total} value={Math.min(progress.loaded,progress.total)}/><span>{progress.loaded>=progress.total?'اكتمل نقل الملف، بانتظار نتيجة الخدمة':Math.floor(progress.loaded/progress.total*100)+'%'}</span></>:<><progress aria-label="تقدم نقل السيرة الذاتية"/><span>جارٍ رفع الملف والتحقق من الجلسة…</span></>}</div>}
 <label className={form.label}><span className={form.srOnly}>السيرة الذاتية PDF</span><select aria-label="السيرة الذاتية PDF" value={doc} onChange={e=>{setDoc(e.target.value);setConsent(false)}} required><option value="">اختر سيرة ذاتية مفحوصة</option>{cvs.data?.map(v=><option key={v.id} value={v.id} disabled={v.status!=='Clean'}>{v.name}{v.status==='Clean'?'':v.status==='Quarantined'?' — قيد الفحص':' — مرفوضة'}</option>)}</select></label>
 {cvs.isPending?<span role="status">جارٍ تحميل السير الذاتية…</span>:cvs.isError?<div role="alert">تعذر تحميل السير الذاتية <Button onClick={()=>cvs.refetch()}>إعادة المحاولة</Button></div>:<button type="button" className={form.refresh} onClick={()=>cvs.refetch()}>تحديث حالة الفحص</button>}
 {cvs.data?.filter(v=>v.status==='Quarantined').map(v=><button type="button" key={v.id} className={form.refresh} disabled={rescan.isPending} onClick={()=>{setNotice('');rescan.mutate(v.id);}}>إعادة فحص {v.name}</button>)}
 <Input aria-label="رسالة تعريفية (اختياري)" placeholder="رسالة تعريفية (اختياري)" maxLength={8000} value={letter} onChange={e=>setLetter(e.target.value)}/>
 <label className={form.consent}><input type="checkbox" required checked={consent} onChange={e=>setConsent(e.target.checked)}/>أوافق على الاحتفاظ بالسيرة الذاتية المختارة لهذا الطلب ومشاركتها مع موظفي التوظيف المخولين في الربيع لمعالجة طلبي، وليس مباشرةً مع صاحب العمل.</label>
 </fieldset>
 <Button variant="accent" className={form.send} type="submit" disabled={!selected||!consent||cvs.isError||upload.isPending||rescan.isPending||submit.isPending}>{submit.isPending?'جارٍ إرسال الطلب…':attempt?'إعادة إرسال الطلب نفسه':'إرسال الطلب'}</Button>
 {notice&&<p className={form.notice} role="alert">{notice}</p>}{attempt&&submit.isError&&<p className={form.notice}>لمنع تكرار طلب مختلف، أعد المحاولة بالبيانات نفسها أو راجع طلباتك.</p>}
 </form>}</main>}</div>;
}
