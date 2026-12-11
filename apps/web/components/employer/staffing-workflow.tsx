'use client';
import {useState,useRef,type FormEvent,type ReactNode} from 'react';
import {useQuery,useQueryClient} from '@tanstack/react-query';
import Link from 'next/link';
import {Button,Input} from '../primitives';
import {StaffingShell,staffingRoot as root} from './staffing-shell';
import {currentSession,httpStatus} from '../../lib/web-application';
import {employerOrganizations,readStaffing,submitStaffing,changeStaffing,validStaffingDetails,canCancel,isStaffingId} from '../../lib/employer-staffing';
import type {Identity} from '../../lib/candidate-collections';
import type {StaffingSnapshot,StaffingDetailsInput,StaffingSubmitInput,OrganizationSnapshot} from '@alrabee/api-client';
import common from './staffing.module.css';
import styles from './staffing-workflow.module.css';
type Mode='new'|'clarify'|'cancel';
const titles={new:'طلب احتياج وظيفي جديد',clarify:'استكمال طلب الاحتياج',cancel:'طلب إلغاء الاحتياج'};
const nodes={new:'21:917',clarify:'21:1003',cancel:'21:1073'};
function State({children,error=false}:{children:ReactNode;error?:boolean}){return <div className={common.state} role={error?'alert':'status'}>{children}</div>;}
function Field({label,children}:{label:string;children:ReactNode}){return <div className={styles.field}><span className={styles.label}>{label}</span>{children}</div>;}
const back=(id?:string)=>id?root+'/'+encodeURIComponent(id):root;
export function StaffingWorkflow({mode,id}:{mode:Mode;id?:string}){
 const session=useQuery({queryKey:['staffing-workflow-session',mode,id],queryFn:({signal})=>currentSession(signal),staleTime:0,gcTime:0,refetchOnMount:'always',refetchOnWindowFocus:false,refetchOnReconnect:false});
 const s=session.data;
 const identity=s?.accountKind==='Employer'&&!session.isError&&!session.isFetching?{userId:s.userId,sessionId:s.sessionId}:null;
 return identity?<WorkflowBody key={identity.userId+':'+identity.sessionId+':'+mode+':'+(id??'')} identity={identity} mode={mode} id={id}/>:<StaffingShell node={nodes[mode]} title={titles[mode]} active={mode==='new'?'new':'list'}>
 {session.isPending||session.isFetching?<State>جارٍ التحقق من الجلسة…</State>:<State error>{s?.accountKind==='Candidate'?'هذه الصفحة لأصحاب العمل فقط.':'سجّل الدخول بحساب صاحب عمل.'} <Link href="/login">تسجيل الدخول</Link><Button onClick={()=>session.refetch()}>إعادة المحاولة</Button></State>}
 </StaffingShell>;
}
function WorkflowBody({identity,mode,id}:{identity:Identity;mode:Mode;id?:string}){
 const [receipt,setReceipt]=useState<StaffingSnapshot|null>(null);
 const client=useQueryClient();
 const completed=(x:StaffingSnapshot)=>{setReceipt(x);void client.invalidateQueries({queryKey:['employer-staffing',identity.userId,identity.sessionId]});void client.invalidateQueries({queryKey:['employer-staffing-detail',identity.userId,identity.sessionId,x.id]});};
 if(receipt)return <StaffingShell node="21:1041" title={mode==='new'?'تم استلام طلب الاحتياج':mode==='clarify'?'تم إرسال الاستكمال':'تم إرسال طلب الإلغاء'} active="list">
 <p className={common.subtitle}>معرّف الطلب: <bdi>{receipt.id}</bdi></p><section className={styles.confirm} data-figma-node="21:1066"><span className={styles.marker} aria-hidden="true">تم</span><h2>{mode==='new'?'تم إرسال طلبك إلى الإدارة':mode==='clarify'?'تم إرسال الاستكمال إلى الإدارة':'تم إرسال طلب الإلغاء إلى الإدارة'}</h2><p>{mode==='cancel'?'طلب الإلغاء قيد مراجعة الإدارة؛ لم يتم إلغاء الاحتياج تلقائيًا.':'لن يُنشر إعلان تلقائيًا. ستراجع الإدارة احتياجك وتتواصل معك.'}</p><Link className={styles.confirmLink} href={root}>متابعة طلباتي</Link></section></StaffingShell>;
 return <StaffingShell node={nodes[mode]} title={titles[mode]} active={mode==='new'?'new':'list'}>{mode==='new'?<NewRequest identity={identity} completed={completed}/>:id&&isStaffingId(id)?<ExistingRequest identity={identity} id={id} mode={mode} completed={completed}/>:<State error>الطلب غير متاح. <Link href={root}>العودة إلى طلباتي</Link></State>}</StaffingShell>;
}
function NewRequest({identity,completed}:{identity:Identity;completed:(x:StaffingSnapshot)=>void}){
 const q=useQuery({queryKey:['staffing-form-organizations',identity.userId,identity.sessionId],queryFn:({signal})=>employerOrganizations(identity,signal),staleTime:0,gcTime:0,refetchOnWindowFocus:false,refetchOnReconnect:false});
 return <><p className={common.subtitle}>أخبر إدارة الربيع باحتياجك؛ الإدارة تعد الإعلان وتنشره</p>{q.isPending?<State>جارٍ تحميل جهات العمل…</State>:q.isError?<State error>تعذر تحميل جهات العمل. <Button onClick={()=>q.refetch()}>إعادة المحاولة</Button></State>:!q.data.length?<State>لا توجد جهة عمل مؤهلة لإرسال الطلب. يجب تسجيل جهة عمل أولًا أو مراجعة الإدارة. <Link href="/employer/organizations/new">تسجيل جهة عمل</Link></State>:<CreateForm identity={identity} organizations={q.data} completed={completed}/>}</>;
}
function CreateForm({identity,organizations,completed}:{identity:Identity;organizations:OrganizationSnapshot[];completed:(x:StaffingSnapshot)=>void}){
 const [mode,setMode]=useState(''),[pending,setPending]=useState(false),[locked,setLocked]=useState(false),[notice,setNotice]=useState('');
 const attempt=useRef<{key:string;input:StaffingSubmitInput}|null>(null),busy=useRef(false);
 async function submit(e:FormEvent<HTMLFormElement>){
  e.preventDefault();if(busy.current)return;
  if(!attempt.current){
   const f=new FormData(e.currentTarget);
   const text=(k:string)=>String(f.get(k)??'').trim();
   const details:StaffingDetailsInput={title:text('title'),headcount:Number(text('headcount')),city:text('city'),employmentType:text('employmentType') as StaffingDetailsInput['employmentType'],workMode:(text('workMode')||null) as StaffingDetailsInput['workMode'],requirements:text('requirements')};
   const organizationId=text('organizationId');
   if(!organizations.some(x=>x.id===organizationId)||!validStaffingDetails(details)){setNotice('تحقق من البيانات المطلوبة وحدود المدخلات.');return;}
   attempt.current={key:crypto.randomUUID(),input:{organizationId,details}};
  }
  busy.current=true;setPending(true);setNotice('');
  try{completed(await submitStaffing(identity,attempt.current.input,attempt.current.key));}
  catch(err){
   const status=httpStatus(err);
   if(status===400){attempt.current=null;setLocked(false);setNotice('رفضت الخدمة البيانات. راجع المدخلات.');}
   else{setLocked(true);setNotice(status===403||status===401?'تعذر اعتماد صلاحية الإرسال. راجع حسابك وطلباته.':status===409?'تعارض في الطلب. راجع قائمة طلباتك قبل أي إرسال جديد.':'تعذر تأكيد الاستلام. أعد المحاولة بنفس البيانات دون إنشاء طلب جديد.');}
  }finally{busy.current=false;setPending(false);}
 }
 return <form className={styles.panel} data-figma-node="21:942" onSubmit={submit}><h2>البيانات المطلوبة</h2>
 <fieldset disabled={pending||locked} className={styles.fields}>
 <Field label="اسم جهة العمل"><select className={styles.control} aria-label="اسم جهة العمل" name="organizationId" required defaultValue={organizations.length===1?organizations[0].id:''}><option value="" disabled>اختر جهة العمل</option>{organizations.map(x=><option key={x.id} value={x.id}>{x.name}</option>)}</select></Field>
 <Field label="المسمى المطلوب"><Input aria-label="المسمى المطلوب" name="title" placeholder="المسمى المطلوب" maxLength={200} required/></Field>
 <Field label="العدد المطلوب"><Input aria-label="العدد المطلوب" name="headcount" placeholder="العدد المطلوب" type="number" min={1} max={1000} step={1} required/></Field>
 <Field label="الموقع ونوع الدوام"><div className={styles.location}><Input aria-label="المدينة" name="city" placeholder="المدينة" maxLength={120} required={mode!=='Remote'}/><select aria-label="نوع الدوام" name="employmentType" className={styles.control} required defaultValue=""><option value="" disabled>نوع الدوام</option><option value="FullTime">دوام كامل</option><option value="PartTime">دوام جزئي</option><option value="Contract">عقد</option><option value="Internship">تدريب</option><option value="Temporary">مؤقت</option></select><select aria-label="نمط العمل" name="workMode" className={styles.control} value={mode} onChange={e=>setMode(e.target.value)}><option value="">نمط العمل (غير محدد)</option><option value="OnSite">حضوري</option><option value="Remote">عن بُعد</option><option value="Hybrid">هجين</option></select></div></Field>
 <Field label="المتطلبات والملاحظات"><textarea className={styles.control} aria-label="المتطلبات والملاحظات" name="requirements" placeholder="المتطلبات والملاحظات" maxLength={16000} required/></Field>
 </fieldset>
 <Button className={styles.submit} variant="accent" type="submit" disabled={pending}>{pending?'جارٍ الإرسال…':locked?'إعادة محاولة الطلب نفسه':'إرسال طلب الاحتياج'}</Button>
 {notice&&<p role="alert" className={styles.notice}>{notice} {locked&&<Link href={root}>مراجعة طلباتي</Link>}</p>}
 </form>;
}
function ExistingRequest({identity,id,mode,completed}:{identity:Identity;id:string;mode:'clarify'|'cancel';completed:(x:StaffingSnapshot)=>void}){
 const q=useQuery({queryKey:['staffing-action',identity.userId,identity.sessionId,id],queryFn:({signal})=>readStaffing(identity,id,signal),staleTime:0,gcTime:0,refetchOnWindowFocus:false,refetchOnReconnect:false});
 const x=q.data;
 return <><p className={common.subtitle}>{x?.title??''} · {mode==='clarify'?'طلبت الإدارة معلومات إضافية':'طلب إلغاء يراجعه فريق الإدارة'}</p>{q.isPending||q.isFetching?<State>جارٍ تحميل الطلب…</State>:q.isError?<State error>الطلب غير متاح أو تعذر تحميله. <Link href={root}>العودة إلى طلباتي</Link></State>:!x||(mode==='clarify'?x.status!=='NeedsInformation':!canCancel(x.status))?<State error>لا يمكن تنفيذ هذا الإجراء في الحالة الحالية. <Link href={back(id)}>عرض التفاصيل</Link></State>:<ActionForm key={x.id+':'+x.revision} original={x} identity={identity} mode={mode} completed={completed} reload={()=>{void q.refetch();}}/>}</>;
}
function ActionForm({identity,original,mode,completed,reload}:{identity:Identity;original:StaffingSnapshot;mode:'clarify'|'cancel';completed:(x:StaffingSnapshot)=>void;reload:()=>void}){
 const [pending,setPending]=useState(false),[blocked,setBlocked]=useState(false),[notice,setNotice]=useState('');
 const busy=useRef(false);
 async function submit(e:FormEvent<HTMLFormElement>){
  e.preventDefault();if(busy.current||blocked)return;
  const f=new FormData(e.currentTarget),reason=String(f.get('reason')??'').trim(),notes=String(f.get('notes')??'').trim();
  const combined=mode==='cancel'&&notes?reason+'\n'+notes:reason;
  if(!reason||combined.length>4000){setNotice('اكتب السبب أو التوضيح بما لا يتجاوز 4000 حرف.');return;}
  const details:StaffingDetailsInput={title:original.title,headcount:original.headcount,city:original.city,employmentType:original.employmentType,requirements:original.requirements,workMode:original.workMode??null};
  busy.current=true;setPending(true);setNotice('');
  try{completed(await changeStaffing(identity,original,{revision:original.revision,command:mode==='clarify'?'Clarify':'RequestCancellation',reason:combined,...(mode==='clarify'?{details}:{})}));}
  catch(err){if(httpStatus(err)===400){setNotice('رفضت الخدمة البيانات. راجع المدخلات.');}else{setBlocked(true);setNotice('تعذر تأكيد الإجراء أو تغيرت حالة الطلب. حدّث البيانات قبل إعادة المحاولة.');}}
  finally{busy.current=false;setPending(false);}
 }
 return <form className={styles.panel} data-figma-node={mode==='clarify'?'21:1028':'21:1098'} onSubmit={submit}><h2>البيانات المطلوبة</h2><fieldset disabled={pending||blocked} className={styles.fields}>
 {mode==='clarify'?<>
 <Field label="ملاحظات الإدارة"><textarea className={styles.control} aria-label="ملاحظات الإدارة" readOnly value={original.clarificationMessage??'لا توجد ملاحظات إضافية متاحة.'}/></Field>
 <Field label="التوضيح المطلوب"><textarea className={styles.control} aria-label="التوضيح المطلوب" name="reason" placeholder="التوضيح المطلوب" maxLength={4000} required/></Field>
 <Field label="مرفق اختياري"><Input aria-label="مرفق اختياري" placeholder="المرفقات غير مدعومة حاليًا" disabled/></Field>
 </>:<>
 <Field label="سبب طلب الإلغاء"><textarea className={styles.control} name="reason" aria-label="سبب طلب الإلغاء" placeholder="سبب طلب الإلغاء" maxLength={4000} required/></Field>
 <Field label="ملاحظات إضافية (اختياري)"><textarea className={styles.control} name="notes" aria-label="ملاحظات إضافية (اختياري)" placeholder="ملاحظات إضافية (اختياري)" maxLength={4000}/></Field>
 </>}
 </fieldset><Button className={styles.submit} variant="accent" type="submit" disabled={pending||blocked}>{pending?'جارٍ الإرسال…':mode==='clarify'?'إرسال الاستكمال':'إرسال طلب الإلغاء'}</Button>
 {notice&&<p className={styles.notice} role="alert">{notice}</p>}{blocked&&<Button onClick={reload}>تحديث حالة الطلب</Button>}
 </form>;
}
