'use client';
import {useState,useRef,type ReactNode,type FormEvent} from 'react';
import {useQuery,useQueryClient} from '@tanstack/react-query';
import Link from 'next/link';
import {Button,Input} from '../primitives';
import {CandidateShell} from './candidate-shell';
import {currentSession,httpStatus} from '../../lib/web-application';
import {readJob} from '../../lib/public-jobs';
import {statusLabels,type Identity} from '../../lib/candidate-collections';
import {validId,readApplication,readHistory,readInterviews,withdraw,canWithdraw,canRespond,respond,submitReport} from '../../lib/candidate-actions';
import type {ApplicationState,InterviewItem,ReportSubmitInput} from '@alrabee/api-client';
import common from '../employer/staffing.module.css';
import form from '../employer/staffing-workflow.module.css';
import styles from './candidate-actions.module.css';
const root='/candidate/applications';
type Mode='detail'|'interviews'|'withdraw'|'report';
const titles={detail:'تفاصيل طلب التوظيف',interviews:'دعوة المقابلة',withdraw:'سحب طلب التوظيف',report:'الإبلاغ عن وظيفة'};
const nodes={detail:'14:290',interviews:'14:344',withdraw:'14:812',report:'14:765'};
function State({children,error=false}:{children:ReactNode;error?:boolean}){return <div className={common.state} role={error?'alert':'status'}>{children}</div>;}
const day=(d:Date,zone='Asia/Aden',time=false)=>new Intl.DateTimeFormat('ar',{dateStyle:'medium',...(time?{timeStyle:'short' as const}:{}),timeZone:zone}).format(d);
function Panel({title,body,status,id}:{title:string;body:string;status?:string;id?:string}){return <article className={common.card} data-figma-node={id}><h2>{title}</h2><p className={common.requirements}>{body}</p><p className={common.status}>{status||'—'}</p></article>;}
function Steps({items,active,onChange}:{items:string[];active:number;onChange:(i:number)=>void}){
 return <nav className={styles.steps} aria-label="أقسام التفاصيل">{items.map((x,i)=><button type="button" aria-pressed={i===active} key={x} onClick={()=>onChange(i)}>{x}</button>)}</nav>;
}
export function CandidateActions({mode,id}:{mode:Mode;id:string}){
 const session=useQuery({queryKey:['candidate-actions-session',mode,id],queryFn:({signal})=>currentSession(signal),staleTime:0,gcTime:0,refetchOnMount:'always',refetchOnWindowFocus:false,refetchOnReconnect:false});
 const s=session.data,identity=s?.accountKind==='Candidate'&&!session.isError&&!session.isFetching?{userId:s.userId,sessionId:s.sessionId}:null;
 return <CandidateShell node={nodes[mode]} title={titles[mode]} active={mode==='report'?'jobs':'applications'}>
 {session.isPending||session.isFetching?<State>جارٍ التحقق من الجلسة…</State>:!identity?<State error>سجّل الدخول بحساب الباحث عن عمل. <Link href="/login">تسجيل الدخول</Link></State>:!validId(id)?<State error>المورد غير متاح.</State>:<div key={identity.userId+':'+identity.sessionId+':'+id+':'+mode}>{mode==='report'?<Report identity={identity} id={id}/>:<Application identity={identity} id={id} mode={mode}/>}</div>}
 </CandidateShell>;
}
function Application({identity,id,mode}:{identity:Identity;id:string;mode:Exclude<Mode,'report'>}){
 const q=useQuery({queryKey:['application-detail',identity.userId,identity.sessionId,id],queryFn:({signal})=>readApplication(identity,id,signal),staleTime:0,gcTime:0,refetchOnWindowFocus:false,refetchOnReconnect:false});
 if(q.isPending||q.isFetching)return <State>جارٍ تحميل الطلب…</State>;
 if(q.isError||!q.data)return <State error>الطلب غير متاح أو تعذر تحميله. <Link href={root}>العودة إلى طلباتي</Link><Button onClick={()=>q.refetch()}>إعادة المحاولة</Button></State>;
 const a=q.data;
 return mode==='detail'?<Detail identity={identity} a={a}/>:mode==='withdraw'?<Withdraw key={a.revision} identity={identity} a={a} reload={()=>{void q.refetch();}}/>:<Interview identity={identity} a={a} reload={()=>{void q.refetch();}}/>;
}
function Detail({identity,a}:{identity:Identity;a:ApplicationState}){
 const h=useQuery({queryKey:['application-history',identity.userId,identity.sessionId,a.id],queryFn:({signal})=>readHistory(identity,a.id,signal),staleTime:0,gcTime:0});
 const [active,setActive]=useState(0);
 const states=['Submitted','Review','Interview'] as const;
 if(h.isPending)return <State>جارٍ تحميل سجل الطلب…</State>;
 if(h.isError)return <State error>تعذر تحميل سجل الطلب. <Button onClick={()=>h.refetch()}>إعادة المحاولة</Button></State>;
 return <><p className={common.subtitle}>معرّف الطلب: <bdi>{a.id}</bdi> · {statusLabels[a.status]}</p>
 <Steps items={['تم الاستلام','قيد المراجعة','المقابلة']} active={active} onChange={i=>{setActive(i);document.getElementById('app-stage-'+i)?.scrollIntoView({block:'nearest'});}}/>
 <section className={styles.timeline}>{states.map((state,i)=>{const event=h.data.filter(x=>x.toStatus===state).at(-1);return <div id={'app-stage-'+i} key={state}><Panel title={statusLabels[state]} body={event?day(event.occurredAt):'لم يسجل هذا الانتقال في سجل الطلب.'} status={a.status===state?'حالي':event?'مكتمل':'غير مسجل'} id={['14:327','14:332','14:337'][i]}/></div>;})}</section>
 <div className={styles.actions}>{canWithdraw(a)&&<Link className={styles.accentLink} href={root+'/'+a.id+'/withdraw'}>سحب الطلب</Link>}<Link href={root+'/'+a.id+'/interviews'}>عرض المقابلات</Link><Link href={root}>العودة إلى طلباتي</Link></div>
 </>;
}
function Withdraw({identity,a,reload}:{identity:Identity;a:ApplicationState;reload:()=>void}){
 const client=useQueryClient(),[pending,setPending]=useState(false),[blocked,setBlocked]=useState(false),[done,setDone]=useState(false),[notice,setNotice]=useState('');const busy=useRef(false);
 async function send(){if(busy.current||blocked||!canWithdraw(a))return;busy.current=true;setPending(true);try{await withdraw(identity,a);setDone(true);void client.invalidateQueries({queryKey:['candidate-applications',identity.userId,identity.sessionId]});}catch{setBlocked(true);setNotice('تعذر تأكيد السحب أو تغيرت حالة الطلب. حدّث البيانات للتحقق.');}finally{busy.current=false;setPending(false);}}
 return <><p className={common.subtitle}>لن يكون الطلب نشطًا بعد السحب</p>{done?<State>تم سحب الطلب. <Link href={root}>العودة إلى طلباتي</Link></State>:!canWithdraw(a)?<State error>لا يمكن سحب الطلب في حالته الحالية. <Link href={root+'/'+a.id}>عرض التفاصيل</Link></State>:<section className={styles.withdraw} data-figma-node="14:843"><span className={styles.marker} aria-hidden="true">!</span><h2>قبل التأكيد</h2><p>سيظهر الطلب في سجلك بحالة مسحوب.</p><p>لا تفترض إمكانية إعادة التقديم بعد السحب.</p><Button variant="accent" onClick={send} disabled={pending||blocked}>{pending?'جارٍ السحب…':'تأكيد السحب'}</Button><Link className={styles.cancel} href={root+'/'+a.id}>إلغاء</Link></section>}
 {notice&&<State error>{notice}<Button onClick={reload}>تحديث البيانات</Button></State>}</>;
}
const interviewLabels:Record<string,string>={Invited:'دعوة جديدة',Confirmed:'مؤكدة',Declined:'مرفوضة',Cancelled:'ملغاة',Completed:'مكتملة'};
function Interview({identity,a,reload}:{identity:Identity;a:ApplicationState;reload:()=>void}){
 const q=useQuery({queryKey:['application-interviews',identity.userId,identity.sessionId,a.id],queryFn:({signal})=>readInterviews(identity,a.id,signal),staleTime:0,gcTime:0,refetchOnWindowFocus:false});
 const [selected,setSelected]=useState('');
 if(q.isPending||q.isFetching)return <State>جارٍ تحميل المقابلات…</State>;
 if(q.isError)return <State error>تعذر تحميل المقابلات. <Button onClick={()=>q.refetch()}>إعادة المحاولة</Button></State>;
 const i=q.data.find(x=>x.id===selected)??q.data.find(x=>['Invited','Confirmed'].includes(x.status))??q.data[0];
 return <><p className={common.subtitle}>إدارة الربيع · {statusLabels[a.status]}</p>{i?<><InterviewCard key={i.id+':'+i.revision} identity={identity} a={a} i={i} refresh={()=>{void q.refetch();}} reload={reload}/>{q.data.length>1&&<label>اختر المقابلة <select aria-label="اختر المقابلة" value={i.id} onChange={e=>setSelected(e.target.value)}>{q.data.map(x=><option key={x.id} value={x.id}>{day(x.startsAt,x.timeZone,true)} · {interviewLabels[x.status]}</option>)}</select></label>}</>:<State>لا توجد دعوة مقابلة متاحة.</State>}</>;
}
function InterviewCard({identity,a,i,refresh,reload}:{identity:Identity;a:ApplicationState;i:InterviewItem;refresh:()=>void;reload:()=>void}){
 const [active,setActive]=useState(0),[pending,setPending]=useState(false),[blocked,setBlocked]=useState(false),[notice,setNotice]=useState('');const busy=useRef(false);
 async function send(command:'Confirm'|'Decline'){if(busy.current||blocked||!canRespond(a,i,command))return;busy.current=true;setPending(true);try{await respond(identity,a,i,command);refresh();}catch{setBlocked(true);setNotice('تعذر تأكيد الرد. حدّث البيانات قبل إعادة المحاولة.');}finally{busy.current=false;setPending(false);}}
 return <><Steps items={['الموعد','طريقة المقابلة','التواصل']} active={active} onChange={n=>{setActive(n);document.getElementById('interview-panel-'+n)?.scrollIntoView({block:'nearest'});}}/>
 <section className={styles.interview}>
 <div id="interview-panel-0"><Panel title="موعد المقابلة" body={day(i.startsAt,i.timeZone,true)+' · '+i.durationMinutes+' دقيقة · '+i.timeZone} status={interviewLabels[i.status]} id="14:381"/></div>
 <div id="interview-panel-1"><Panel title="طريقة المقابلة" body={i.mode==='Remote'?'عن بُعد':'حضورية'} status="إدارة الربيع" id="14:386"/></div>
 <div id="interview-panel-2"><Panel title="تعليمات الإدارة" body={i.instructions} id="14:391"/></div>
 </section><div className={styles.actions}>
 <Button variant="accent" onClick={()=>send('Confirm')} disabled={blocked||pending||!canRespond(a,i,'Confirm')}>تأكيد الموعد</Button>
 {canRespond(a,i,'Decline')&&<Button onClick={()=>send('Decline')} disabled={blocked||pending}>رفض الدعوة</Button>}
 <Link href={root+'/'+a.id}>تفاصيل الطلب</Link></div>
 {notice&&<State error>{notice}<Button onClick={reload}>تحديث البيانات</Button></State>}
 </>;
}
function Report({identity,id}:{identity:Identity;id:string}){
 const q=useQuery({queryKey:['report-public-job',id],queryFn:({signal})=>readJob(process.env.NEXT_PUBLIC_API_BASE_URL??'',id,signal),staleTime:0,gcTime:0});
 const [pending,setPending]=useState(false),[locked,setLocked]=useState(false),[done,setDone]=useState(false),[notice,setNotice]=useState('');
 const attempt=useRef<ReportSubmitInput|null>(null),busy=useRef(false);
 async function submit(e:FormEvent<HTMLFormElement>){e.preventDefault();if(busy.current||q.data?.id!==id)return;
 if(!attempt.current){const f=new FormData(e.currentTarget),reason=String(f.get('reason')??'').trim(),details=String(f.get('details')??'').trim(),description=[reason,details].filter(Boolean).join('\n'),category=String(f.get('category')) as ReportSubmitInput['category'];
 if(!reason||description.length>2000||/[\p{Cc}\p{Cf}]/u.test(description.replace(/[\r\n\t]/g,''))){setNotice('راجع الوصف؛ الحد الإجمالي 2000 حرف.');return;}
 attempt.current={reportId:crypto.randomUUID(),category,description};}
 busy.current=true;setPending(true);setNotice('');try{await submitReport(identity,id,attempt.current);setDone(true);}catch(e){if(httpStatus(e)===400){attempt.current=null;setLocked(false);setNotice('رفضت الخدمة البيانات. راجع المدخلات.');}else{setLocked(true);setNotice(httpStatus(e)===429?'بلغت حد البلاغات؛ أعد المحاولة لاحقًا بنفس البلاغ.':httpStatus(e)===409?'يوجد تعارض أو بلاغ سابق قيد المراجعة.':'تعذر تأكيد الإرسال. أعد المحاولة بنفس البلاغ.');}}finally{busy.current=false;setPending(false);}}
 return <><p className={common.subtitle}>ساعدنا على إبقاء المنصة آمنة</p>{q.isPending?<State>جارٍ التحقق من الوظيفة…</State>:q.isError||q.data?.id!==id?<State error>الوظيفة غير متاحة. <Link href="/jobs">استكشف الوظائف</Link></State>:done?<State>تم استلام البلاغ وإحالته إلى إدارة الربيع. <Link href={'/jobs/'+id}>العودة للوظيفة</Link></State>:<form className={form.panel+' '+styles.report} data-figma-node="14:796" onSubmit={submit}><h2>البيانات المطلوبة</h2><fieldset disabled={pending||locked} className={form.fields}>
 <label className={form.field}><span className={form.label}>سبب البلاغ</span><Input name="reason" aria-label="سبب البلاغ" placeholder="سبب البلاغ" maxLength={2000} required/></label>
 <label className={form.field}><span className={form.label}>نوع المخالفة</span><select className={form.control} name="category" aria-label="نوع المخالفة" required defaultValue=""><option value="" disabled>نوع المخالفة</option><option value="Misleading">معلومات مضللة</option><option value="Fraud">احتيال</option><option value="Inappropriate">محتوى غير مناسب</option><option value="Other">أخرى</option></select></label>
 <label className={form.field}><span className={form.label}>تفاصيل إضافية</span><textarea className={form.control} name="details" aria-label="تفاصيل إضافية" placeholder="تفاصيل إضافية" maxLength={2000}/></label>
 <label className={form.field}><span className={form.label}>مرفق اختياري</span><Input disabled aria-label="مرفق اختياري" placeholder="المرفقات غير مدعومة حاليًا"/></label></fieldset>
 <Button className={form.submit} variant="accent" type="submit" disabled={pending}>{pending?'جارٍ الإرسال…':locked?'إعادة محاولة البلاغ نفسه':'إرسال البلاغ'}</Button>{notice&&<p role="alert">{notice}</p>}</form>}</>;
}
