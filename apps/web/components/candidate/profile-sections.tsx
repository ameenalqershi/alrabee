'use client';
import {useState,useRef,type FormEvent,type ReactNode} from 'react';
import {useQuery,useQueryClient} from '@tanstack/react-query';
import Link from 'next/link';
import {CandidateShell} from './candidate-shell';
import {Input,Button} from '../primitives';
import {currentSession,httpStatus} from '../../lib/web-application';
import {readProfile} from '../../lib/web-account';
import {dateText,today,parseDate,validExperience,validEducation,validPreferences,validSkills,saveSection,ownedCvs,writeCv,removeCv,scanCv,downloadCv} from '../../lib/candidate-profile-sections';
import type {Identity} from '../../lib/candidate-collections';
import type {ProfileResponse,ExperienceEntry,EducationEntry,CandidatePreferences,CvMetadata} from '@alrabee/api-client';
import common from '../employer/staffing.module.css';
import form from '../employer/staffing-workflow.module.css';
import styles from './profile-sections.module.css';
type Mode='cvs'|'experience'|'education'|'preferences';
const titles={cvs:'إدارة السيرة الذاتية',experience:'الخبرات المهنية',education:'التعليم والشهادات',preferences:'المهارات وتفضيلات العمل'};
const nodes={cvs:'14:398',experience:'14:457',education:'14:504',preferences:'14:551'};
const subtitles={cvs:'اختر المستند الذي تستخدمه في التقديم',experience:'أضف خبراتك الوظيفية',education:'أكمل مؤهلاتك المهنية',preferences:'خصص تفضيلاتك المهنية'};
const buttons={experience:'حفظ الخبرة',education:'حفظ المؤهل',preferences:'حفظ التفضيلات'};
const root='/candidate/profile';
function State({children,error=false}:{children:ReactNode;error?:boolean}){return <div className={common.state} role={error?'alert':'status'}>{children}</div>;}
export function ProfileSections({mode}:{mode:Mode}){
 const q=useQuery({queryKey:['profile-section-session',mode],queryFn:({signal})=>currentSession(signal),staleTime:0,gcTime:0,refetchOnMount:'always',refetchOnWindowFocus:false,refetchOnReconnect:false});
 const s=q.data,identity=s?.accountKind==='Candidate'&&!q.isError&&!q.isFetching?{userId:s.userId,sessionId:s.sessionId}:null;
 return <CandidateShell node={nodes[mode]} title={titles[mode]} active="profile"><p className={common.subtitle}>{subtitles[mode]}</p>
 {q.isPending||q.isFetching?<State>جارٍ التحقق من الجلسة…</State>:!identity?<State error>سجّل الدخول بحساب الباحث عن عمل. <Link href="/login">تسجيل الدخول</Link></State>:<div key={identity.userId+':'+identity.sessionId+':'+mode}>{mode==='cvs'?<Cvs identity={identity}/>:<ProfileEditor identity={identity} mode={mode}/>}</div>}
 </CandidateShell>;
}
function ProfileEditor({identity,mode}:{identity:Identity;mode:Exclude<Mode,'cvs'>}){
 const key=['candidate-profile',identity.userId,identity.sessionId];
 const q=useQuery({queryKey:key,queryFn:({signal})=>readProfile(identity,signal),staleTime:0,gcTime:0,refetchOnMount:'always',refetchOnWindowFocus:false,refetchOnReconnect:false});
 const client=useQueryClient();const [notice,setNotice]=useState('');
 if(q.isPending||q.isFetching)return <State>جارٍ تحميل الملف المهني…</State>;
 if(q.isError||!q.data)return <State error>تعذر تحميل الملف المهني. <Button onClick={()=>q.refetch()}>إعادة المحاولة</Button></State>;
 return <><Editor key={mode+':'+q.data.version} identity={identity} mode={mode} snapshot={q.data} completed={r=>{client.setQueryData(key,r);setNotice('تم حفظ التعديلات.');}} reload={()=>{setNotice('');void q.refetch();}} clearNotice={()=>setNotice('')}/>{notice&&<p className={styles.notice} role="status">{notice}</p>}</>;
}
function Field({label,children}:{label:string;children:ReactNode}){return <div className={form.field}><span className={form.label}>{label}</span>{children}</div>;}
function DateFields({start,end}:{start?:Date;end?:Date|null}){
 return <div className={styles.dates}><label><span>البداية</span><Input aria-label="تاريخ البداية" name="start" type="date" min="1900-01-01" max={today()} defaultValue={dateText(start)} required/></label><label><span>النهاية (اختياري)</span><Input aria-label="تاريخ النهاية" name="end" type="date" min="1900-01-01" max={today()} defaultValue={dateText(end)}/></label></div>;
}
function Editor({identity,mode,snapshot,completed,reload,clearNotice}:{identity:Identity;mode:Exclude<Mode,'cvs'>;snapshot:ProfileResponse;completed:(r:ProfileResponse)=>void;reload:()=>void;clearNotice:()=>void}){
 const [index,setIndex]=useState(-1),[pending,setPending]=useState(false),[blocked,setBlocked]=useState(false),[error,setError]=useState(''),[confirmRemove,setConfirmRemove]=useState(false);
 const lock=useRef(false);
 const exp=mode==='experience'?snapshot.experience[index]:undefined,edu=mode==='education'?snapshot.education[index]:undefined,p=snapshot.preferences;
 const count=mode==='experience'?snapshot.experience.length:snapshot.education.length;
 const limit=mode==='experience'?30:20;
 async function run(patch:Parameters<typeof saveSection>[2]){
  if(lock.current||blocked)return;lock.current=true;setPending(true);setError('');clearNotice();
  try{completed(await saveSection(identity,snapshot,patch));setIndex(-1);setConfirmRemove(false);}
  catch(e){setBlocked(true);setError(httpStatus(e)===409?'تغيرت نسخة الملف. أعد تحميلها قبل تعديل البيانات.':'تعذر تأكيد الحفظ. أعد تحميل الملف قبل إعادة المحاولة.');}
  finally{lock.current=false;setPending(false);}
 }
 async function submit(e:FormEvent<HTMLFormElement>){
  e.preventDefault();if(lock.current||blocked)return;
  const f=new FormData(e.currentTarget),get=(k:string)=>String(f.get(k)??'').trim();
  try{
   if(mode==='experience'||mode==='education'){
    const start=parseDate(get('start')),end=get('end')?parseDate(get('end')):null;
    if(index<0&&count>=limit)throw Error('limit');
    if(mode==='experience'){const x:ExperienceEntry={title:get('title'),employer:get('employer'),start,end,description:get('description')||null};if(!validExperience(x))throw Error('invalid');const items=[...snapshot.experience];if(index<0)items.push(x);else items[index]=x;await run({experience:items.map(x=>({...x,end:x.end??null,description:x.description??null}))});}
    else{const x:EducationEntry={institution:get('institution'),qualification:get('qualification'),start,end};if(!validEducation(x))throw Error('invalid');const items=[...snapshot.education];if(index<0)items.push(x);else items[index]=x;await run({education:items.map(x=>({...x,end:x.end??null}))});}
   }else{
    const skills=get('skills')===snapshot.skills.join('، ')?snapshot.skills:get('skills').split(/[،,]/).map(s=>s.trim()).filter(Boolean);
    const workMode=(get('workMode')||null) as CandidatePreferences['workMode'];
    const preferences:CandidatePreferences={desiredTitle:get('desiredTitle')||null,desiredCity:get('desiredCity')||null,employmentType:(get('employmentType')||null) as CandidatePreferences['employmentType'],workMode,remote:workMode===null?p.remote??false:workMode==='Remote'};
    if(!validSkills(skills)||!validPreferences(preferences))throw Error('invalid');await run({skills,preferences});
   }
  }catch{setError('تحقق من الحقول والتواريخ والحدود المسموحة.');}
 }
 const changeIndex=(n:number)=>{setIndex(n);setConfirmRemove(false);setError('');clearNotice();};
 return <>
 <form className={form.panel+' '+styles.editor} data-figma-node={mode==='experience'?'14:488':mode==='education'?'14:535':'14:582'} key={index} onSubmit={submit}><h2>البيانات المطلوبة</h2>
 <fieldset disabled={pending||blocked} className={form.fields}>
 {mode==='experience'?<>
 <Field label="المسمى الوظيفي"><Input name="title" aria-label="المسمى الوظيفي" placeholder="المسمى الوظيفي" maxLength={160} defaultValue={exp?.title??''} required/></Field>
 <Field label="اسم الشركة"><Input name="employer" aria-label="اسم الشركة" placeholder="اسم الشركة" maxLength={160} defaultValue={exp?.employer??''} required/></Field>
 <Field label="تاريخ البداية والنهاية"><DateFields start={exp?.start} end={exp?.end}/></Field>
 <Field label="وصف المسؤوليات"><textarea name="description" className={form.control} aria-label="وصف المسؤوليات" placeholder="وصف المسؤوليات" defaultValue={exp?.description??''} maxLength={2000}/></Field>
 </>:mode==='education'?<>
 <Field label="المؤسسة التعليمية"><Input name="institution" aria-label="المؤسسة التعليمية" placeholder="المؤسسة التعليمية" maxLength={160} defaultValue={edu?.institution??''} required/></Field>
 <Field label="المؤهل أو الشهادة"><Input name="qualification" aria-label="المؤهل أو الشهادة" placeholder="المؤهل أو الشهادة" maxLength={160} defaultValue={edu?.qualification??''} required/></Field>
 <Field label="تاريخ بدء الدراسة"><Input name="start" aria-label="تاريخ بدء الدراسة" type="date" min="1900-01-01" max={today()} defaultValue={dateText(edu?.start)} required/></Field>
 <Field label="تاريخ التخرج (اختياري)"><Input name="end" aria-label="تاريخ التخرج (اختياري)" type="date" min="1900-01-01" max={today()} defaultValue={dateText(edu?.end)}/></Field>
 </>:<>
 <Field label="المهارات (مثال: C#)"><Input name="skills" aria-label="المهارات" placeholder="المهارات (مثال: C#)" maxLength={4100} defaultValue={snapshot.skills.join('، ')}/></Field>
 <Field label="المسمى المهني المطلوب"><Input name="desiredTitle" aria-label="المسمى المهني المطلوب" placeholder="المسمى المهني المطلوب" maxLength={160} defaultValue={p.desiredTitle??''}/></Field>
 <Field label="المدينة المفضلة"><Input name="desiredCity" aria-label="المدينة المفضلة" placeholder="المدينة المفضلة" maxLength={120} defaultValue={p.desiredCity??''}/></Field>
 <Field label="نوع الدوام / نمط العمل"><div className={styles.pair}><select name="employmentType" className={form.control} aria-label="نوع الدوام" defaultValue={p.employmentType??''}><option value="">نوع الدوام (غير محدد)</option><option value="FullTime">دوام كامل</option><option value="PartTime">دوام جزئي</option><option value="Contract">عقد</option><option value="Internship">تدريب</option><option value="Temporary">مؤقت</option></select><select name="workMode" className={form.control} aria-label="نمط العمل" defaultValue={p.workMode??''}><option value="">نمط العمل (غير محدد)</option><option value="OnSite">حضوري</option><option value="Remote">عن بُعد</option><option value="Hybrid">هجين</option></select></div></Field>
 </>}
 </fieldset><Button className={form.submit} type="submit" variant="accent" disabled={pending||blocked||(mode!=='preferences'&&index<0&&count>=limit)}>{pending?'جارٍ الحفظ…':buttons[mode]}</Button>
 {error&&<p role="alert">{error}</p>}{blocked&&<Button onClick={reload}>إعادة تحميل البيانات</Button>}
 </form>
 {mode!=='preferences'&&<section className={styles.records} aria-label="السجلات المحفوظة">
 <div className={styles.recordHead}><h2>السجلات المحفوظة ({count}/{limit})</h2>{index>=0&&<Button disabled={pending||blocked} onClick={()=>changeIndex(-1)}>إضافة سجل جديد</Button>}</div>
 {(mode==='experience'?snapshot.experience:snapshot.education).map((x,i)=><div className={styles.record} key={i}><span>{'title' in x?x.title:x.qualification} · {'employer' in x?x.employer:x.institution}</span><span>{dateText(x.start)} — {dateText(x.end)||'مستمر'}</span><Button disabled={pending||blocked} onClick={()=>changeIndex(i)}>تعديل {i+1}</Button></div>)}
 {index>=0&&<div>{confirmRemove?<><p>هل تريد حذف هذا السجل؟</p><Button disabled={pending||blocked} onClick={()=>void run(mode==='experience'?{experience:snapshot.experience.filter((_,i)=>i!==index)}:{education:snapshot.education.filter((_,i)=>i!==index)})}>تأكيد حذف السجل</Button><Button onClick={()=>setConfirmRemove(false)}>إلغاء</Button></>:<Button disabled={pending||blocked} onClick={()=>setConfirmRemove(true)}>حذف السجل المحدد</Button>}</div>}
 </section>}
 <p className={styles.notice}><Link href={root}>العودة إلى الملف المهني</Link></p>
 </>;
}
const cvLabels:Record<string,string>={Clean:'جاهزة',Quarantined:'قيد الفحص',Rejected:'مرفوضة'};
function Cvs({identity}:{identity:Identity}){
 const q=useQuery({queryKey:['managed-cvs',identity.userId,identity.sessionId],queryFn:({signal})=>ownedCvs(identity,signal),staleTime:0,gcTime:0,refetchOnWindowFocus:false,refetchOnReconnect:false});
 const [file,setFile]=useState<File|null>(null),[selected,setSelected]=useState(''),[sort,setSort]=useState(false),[pending,setPending]=useState(false),[blocked,setBlocked]=useState(false),[notice,setNotice]=useState(''),[error,setError]=useState(''),[confirm,setConfirm]=useState<'delete'|'replace'|null>(null);
 const input=useRef<HTMLInputElement|null>(null),lock=useRef(false),client=useQueryClient();
 const rows=q.data??[],active=rows.find(x=>x.id===selected);
 const items=sort?[...rows].sort((a,b)=>b.createdAt.getTime()-a.createdAt.getTime()):rows;
 async function act(action:'upload'|'replace'|'delete'|'scan'|'download',cv?:CvMetadata){
  if(lock.current||blocked||action!=='upload'&&!cv)return;
  lock.current=true;setPending(true);setError('');setNotice('');setConfirm(null);
  try{
   if(action==='download'){const blob=await downloadCv(identity,cv!);const url=URL.createObjectURL(blob);const a=document.createElement('a');a.href=url;a.download=cv!.name;document.body.append(a);a.click();a.remove();setTimeout(()=>URL.revokeObjectURL(url),1000);setNotice('تم تجهيز الملف للتنزيل.');return;}
   if(action==='upload'||action==='replace'){if(!file)throw Error('No file');const result=await writeCv(identity,file,action==='replace'?cv:undefined);setNotice(result.status==='Clean'?'تم رفع الملف واجتاز الفحص':result.status==='Quarantined'?'تم رفع الملف وهو قيد الفحص':'الملف مرفوض');setFile(null);if(input.current)input.current.value='';setSelected(result.id);}
   else if(action==='delete'){await removeCv(identity,cv!);setSelected('');setNotice('تم حذف الملف.');}
   else{const result=await scanCv(identity,cv!);setNotice(cvLabels[result.status]);}
   const refreshed=await q.refetch();if(refreshed.isError){setBlocked(true);setError('تمت العملية لكن تعذر تحديث القائمة. أعد تحميلها.');}
   await client.invalidateQueries({queryKey:['profile-cvs',identity.userId,identity.sessionId]});
  }catch(e){const status=httpStatus(e);setError(status===409?'الملف مستخدم في طلب سابق أو تم بلوغ الحد الأقصى.':'تعذر تنفيذ العملية أو تأكيدها. راجع الملف والقائمة قبل إعادة المحاولة.');if(action!=='download')setBlocked(true);}
  finally{lock.current=false;setPending(false);}
 }
 const disabled=pending||blocked||q.isFetching||q.isError;
 return <>
 <div className={common.toolbar+' '+styles.cvToolbar}><Input type="file" accept=".pdf,application/pdf" aria-label="رفع سيرة ذاتية" onChange={e=>{input.current=e.currentTarget;setFile(e.target.files?.[0]??null);}} disabled={disabled}/><Button variant="accent" disabled={!file||disabled||rows.length>=10} onClick={()=>void act('upload')}>رفع ملف</Button></div>
 <div className={styles.tabs}><Button disabled={pending} aria-pressed={!sort} variant={!sort?'accent':'primary'} onClick={()=>setSort(false)}>كل المستندات</Button><span>PDF فقط</span><Button disabled={pending} aria-pressed={sort} variant={sort?'accent':'primary'} onClick={()=>setSort(true)}>الأحدث</Button></div>
 {q.isPending?<State>جارٍ تحميل المستندات…</State>:q.isError?<State error>تعذر تحميل المستندات. <Button onClick={()=>q.refetch()}>إعادة المحاولة</Button></State>:items.length?<section className={common.table+' '+styles.cvTable} data-figma-node="14:439"><div className={common.columns}><span>العنصر</span><span>التفاصيل</span><span>الحالة</span></div>{items.map(cv=><button key={cv.id} type="button" className={common.row+' '+styles.cvRow} aria-pressed={selected===cv.id} disabled={disabled} onClick={()=>{setSelected(cv.id);setConfirm(null);setNotice('');setError('');}}><strong>{cv.name}</strong><span>PDF · {Math.round(cv.sizeBytes/1024)} كيلوبايت · {dateText(cv.createdAt)}</span><span>{cvLabels[cv.status]}</span></button>)}</section>:<State>لا توجد مستندات بعد. ارفع سيرة ذاتية بصيغة PDF.</State>}
 <p className={common.count}>عرض {rows.length} سجلات · الحد الأقصى 10</p>
 {active&&<div className={styles.cvActions}><strong>{active.name}</strong><Button disabled={disabled||active.status!=='Clean'} onClick={()=>void act('download',active)}>تنزيل</Button><Button disabled={disabled||active.status!=='Quarantined'} onClick={()=>void act('scan',active)}>إعادة الفحص</Button><Button disabled={disabled||!file} onClick={()=>setConfirm('replace')}>استبدال بالملف المحدد</Button><Button disabled={disabled} onClick={()=>setConfirm('delete')}>حذف الملف</Button></div>}
 {confirm&&active&&<State>تأكيد {confirm==='delete'?'حذف':'استبدال'} المستند المحدد؟ <Button disabled={disabled} onClick={()=>void act(confirm,active)}>تأكيد العملية</Button><Button onClick={()=>setConfirm(null)}>إلغاء</Button></State>}
 {pending&&<p role="status">جارٍ تنفيذ العملية…</p>}{notice&&<p role="status">{notice}</p>}{error&&<p role="alert">{error}</p>}{blocked&&<Button disabled={pending} onClick={async()=>{const r=await q.refetch();if(!r.isError){setBlocked(false);setSelected('');setFile(null);if(input.current)input.current.value='';setError('');}}}>تحديث قائمة الملفات</Button>}
 <p className={styles.notice}>اختر السيرة التي اجتازت الفحص عند التقديم للوظيفة. <Link href={root}>العودة إلى الملف المهني</Link></p>
 </>;
}
