'use client';
import {useState} from 'react';
import Link from 'next/link';
import {useQuery,useMutation} from '@tanstack/react-query';
import {Button} from '../primitives';
import {PublicHeader} from './header';
import {readJob,jobMeta,confidentialEmployer} from '../../lib/public-jobs';
import {splitDescription} from '../../lib/job-description';
import {saveWebJob} from '../../lib/web-saved-job';
import styles from './job-detail.module.css';

// Generated ES5 Error subclasses may not preserve instanceof across bundles.
function httpStatus(error:unknown):number|undefined {
 if(typeof error!=='object'||error===null||!('response' in error))return;
 const response=error.response;
 return typeof response==='object'&&response!==null&&'status' in response&&typeof response.status==='number'?response.status:undefined;
}
export function JobDetail({id}:{id:string}){
 const valid=/^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i.test(id);
 const query=useQuery({queryKey:['public-job',id],enabled:valid,queryFn:({signal})=>readJob(process.env.NEXT_PUBLIC_API_BASE_URL??'',id,signal)});
 const [notice,setNotice]=useState('');
 const save=useMutation({mutationFn:()=>saveWebJob(id),onSuccess:()=>setNotice('تم حفظ الوظيفة'),onError:e=>setNotice(httpStatus(e)===401?'سجّل الدخول لحفظ الوظيفة':httpStatus(e)===403?'لا تملك صلاحية حفظ الوظيفة':'تعذر حفظ الوظيفة، حاول مجدداً')});
 const unavailable=!valid||httpStatus(query.error)===404;
 const job=query.data;
 const desc=job?splitDescription(job.description):null;
 async function share(){try{if(navigator.share){await navigator.share({title:job?.title,url:window.location.href});}else{await navigator.clipboard.writeText(window.location.href);setNotice('تم نسخ رابط الوظيفة');}}catch(e){if(!(e instanceof DOMException&&e.name==='AbortError'))setNotice('تعذرت مشاركة الرابط');}}
 return <div className={styles.page} data-figma-node="1:128"><PublicHeader/><main className={styles.main}>
 {unavailable?<div className={styles.state} role="status">هذه الوظيفة غير متاحة. <Link href="/jobs">العودة إلى الوظائف</Link></div>:query.isPending?<div className={styles.state} role="status">جارٍ تحميل تفاصيل الوظيفة…</div>:query.isError?<div className={styles.state} role="alert">تعذر تحميل تفاصيل الوظيفة <Button onClick={()=>query.refetch()}>إعادة المحاولة</Button></div>:job&&desc?<><h1 className={styles.title} data-figma-node="1:140">{job.title}</h1><p className={styles.meta} data-figma-node="1:141">{confidentialEmployer} · {jobMeta(job)}</p>
 <div className={styles.content}><article className={styles.description} data-figma-node="1:150"><h2>عن الوظيفة</h2>{desc.intro&&<p className={styles.intro}>{desc.intro}</p>}{desc.sections.map(s=><section key={s.title} className={styles.section}><h3>{s.title}</h3><p>{s.text}</p></section>)}</article>
 <aside className={styles.summary} data-figma-node="1:142"><h2>فرصتك تبدأ الآن</h2><p className={styles.expires}>{job.expiresAt?'التقديم متاح حتى '+new Intl.DateTimeFormat('ar',{day:'numeric',month:'long',timeZone:'Asia/Aden'}).format(job.expiresAt):'لم يُحدد موعد انتهاء التقديم'}</p><Link className={styles.apply} href={'/jobs/'+encodeURIComponent(id)+'/apply'}>قدّم الآن</Link><Button className={styles.save} disabled={save.isPending||save.isSuccess} onClick={()=>{setNotice('');save.mutate()}}>{save.isSuccess?'تم حفظ الوظيفة':'حفظ الوظيفة'}</Button><button className={styles.share} onClick={share}>شارك هذه الوظيفة مع أصدقائك</button><Link className={styles.share} href={'/jobs/'+encodeURIComponent(id)+'/report'}>الإبلاغ عن وظيفة</Link>{notice&&<p className={styles.feedback} role="status">{notice}</p>}</aside></div></>:null}
 </main></div>;
}
