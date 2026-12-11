'use client';
import {useState,useRef,type FormEvent,type ReactNode} from 'react';
import {useInfiniteQuery,useQuery,useQueryClient} from '@tanstack/react-query';
import Link from 'next/link';
import {Button,Input} from '../primitives';
import {StaffingShell,staffingRoot as root} from './staffing-shell';
import {currentSession,httpStatus} from '../../lib/web-application';
import {listStaffing,readStaffing,isStaffingId} from '../../lib/employer-staffing';
import {organizations,validOrganization,saveOrganization,readMessages,sendMessage,readNotices,markNotice,type Notice} from '../../lib/employer-coordination';
import type {Identity} from '../../lib/candidate-collections';
import type {OrganizationSnapshot,OrganizationInput} from '@alrabee/api-client';
import common from './staffing.module.css';
import form from './staffing-workflow.module.css';
import styles from './employer-services.module.css';
type Mode='messages'|'organization'|'notifications'|'register';
const title={messages:'التواصل مع إدارة الربيع',organization:'بيانات جهة العمل',notifications:'إشعارات طلباتي',register:'تسجيل جهة عمل'};
const node={messages:'21:1108',organization:'21:1150',notifications:'21:1194',register:'21:1240'};
const subtitle={messages:'المراسلات المتعلقة بطلبات الاحتياج',organization:'بيانات التواصل الخاصة بطلبات الاحتياج',notifications:'تنبيهات من إدارة الربيع فقط',register:'حساب لإرسال الاحتياجات ومتابعتها فقط'};
function State({children,error=false}:{children:ReactNode;error?:boolean}){return <div className={common.state} role={error?'alert':'status'}>{children}</div>;}
const date=(d:Date|string)=>new Intl.DateTimeFormat('ar',{dateStyle:'medium',timeZone:'Asia/Aden'}).format(new Date(d));
export function EmployerServices({mode,id}:{mode:Mode;id?:string}){
 const q=useQuery({queryKey:['employer-services-session',mode,id],queryFn:({signal})=>currentSession(signal),staleTime:0,gcTime:0,refetchOnMount:'always',refetchOnWindowFocus:false,refetchOnReconnect:false});
 const s=q.data,identity=s?.accountKind==='Employer'&&!q.isError&&!q.isFetching?{userId:s.userId,sessionId:s.sessionId}:null;
 return <StaffingShell node={node[mode]} title={title[mode]} active={mode==='register'?'organization':mode} standalone={mode==='register'}>
 <p className={common.subtitle}>{subtitle[mode]}</p>
 {q.isPending||q.isFetching?<State>جارٍ التحقق من الجلسة…</State>:!identity?<State error>{s?.accountKind==='Candidate'?'هذه الصفحة لأصحاب العمل فقط.':'سجّل الدخول بحساب صاحب عمل أولًا.'} <Link href="/login">تسجيل الدخول</Link> <Link href="/register">إنشاء حساب صاحب عمل</Link></State>:<div key={identity.userId+':'+identity.sessionId+':'+mode+':'+(id??'')}>
 {mode==='messages'?(id&&isStaffingId(id)?<Thread identity={identity} id={id}/>:id?<State error>الطلب غير متاح.</State>:<RequestPicker identity={identity}/>):mode==='notifications'?<Notices identity={identity}/>:<Organizations identity={identity} create={mode==='register'}/>}
 </div>}</StaffingShell>;
}
function RequestPicker({identity}:{identity:Identity}){
 const q=useInfiniteQuery({queryKey:['message-requests',identity.userId,identity.sessionId],initialPageParam:null as string|null,queryFn:({pageParam,signal})=>listStaffing(identity,pageParam,signal),getNextPageParam:p=>p.next??undefined,staleTime:0,gcTime:0});
 if(q.isPending)return <State>جارٍ تحميل الطلبات…</State>;
 if(q.isError&&!q.data)return <State error>تعذر تحميل الطلبات. <Button onClick={()=>q.refetch()}>إعادة المحاولة</Button></State>;
 const rows=[...new Map(q.data?.pages.flatMap(p=>p.items).map(x=>[x.id,x])).values()];
 return <div className={common.details}><h2>اختر طلب الاحتياج للمراسلة</h2>{rows.length?rows.map(x=><Link key={x.id} className={common.row} href={root+'/'+x.id+'/messages'}>{x.title}</Link>):<State>لا توجد طلبات متاحة للمراسلة.</State>}{q.hasNextPage&&<Button onClick={()=>q.fetchNextPage()} disabled={q.isFetchingNextPage}>عرض المزيد</Button>}</div>;
}
function Thread({identity,id}:{identity:Identity;id:string}){
 const request=useQuery({queryKey:['message-request',identity.userId,identity.sessionId,id],queryFn:({signal})=>readStaffing(identity,id,signal),staleTime:0,gcTime:0});
 if(request.isPending)return <State>جارٍ تحميل الطلب…</State>;
 if(request.isError||!request.data)return <State error>الطلب غير متاح. <Link href="/employer/messages">اختيار طلب آخر</Link></State>;
 return <MessageList identity={identity} id={id} closed={['Cancelled','Rejected'].includes(request.data.status)}/>;
}
function MessageList({identity,id,closed}:{identity:Identity;id:string;closed:boolean}){
 const q=useInfiniteQuery({queryKey:['staffing-messages',identity.userId,identity.sessionId,id],initialPageParam:null as string|null,queryFn:({pageParam,signal})=>readMessages(identity,id,pageParam,signal),getNextPageParam:p=>p.next??undefined,staleTime:0,gcTime:0,refetchOnWindowFocus:false});
 const [body,setBody]=useState(''),[pending,setPending]=useState(false),[notice,setNotice]=useState(''),[locked,setLocked]=useState(false);
 const attempt=useRef<{id:string;body:string}|null>(null),busy=useRef(false);
 async function submit(e:FormEvent<HTMLFormElement>){
  e.preventDefault();if(busy.current||closed)return;
  if(!attempt.current){if(!body.trim()||body.trim().length>2000)return;attempt.current={id:crypto.randomUUID(),body:body.trim()};}
  busy.current=true;setPending(true);setNotice('');
  try{await sendMessage(identity,id,attempt.current.body,attempt.current.id);attempt.current=null;setBody('');setLocked(false);await q.refetch();setNotice('تم إرسال الرسالة.');}
  catch(e){if(httpStatus(e)===400){attempt.current=null;setLocked(false);setNotice('راجع نص الرسالة.');}else{setLocked(true);setNotice('تعذر تأكيد الإرسال. راجع المراسلات أو أعد المحاولة بنفس الرسالة.');}}
  finally{busy.current=false;setPending(false);}
 }
 if(q.isPending)return <State>جارٍ تحميل المراسلات…</State>;
 if(q.isError&&!q.data)return <State error>تعذر تحميل المراسلات. <Button onClick={()=>q.refetch()}>إعادة المحاولة</Button></State>;
 const rows=[...new Map(q.data?.pages.flatMap(p=>p.items).map(m=>[m.id,m])).values()];
 return <><form className={common.details} onSubmit={submit}>
 {rows.map(m=><article className={common.card} key={m.id}><h2>{m.senderRole==='Staff'?'إدارة الربيع':'جهة العمل'}</h2><p className={common.requirements}>{m.body}</p><p className={common.status}>{m.senderRole==='Staff'?'وارد':'مرسل'}</p></article>)}
 {!rows.length&&<State>لا توجد مراسلات بعد.</State>}
 {q.hasNextPage&&<Button onClick={()=>q.fetchNextPage()} disabled={q.isFetchingNextPage}>عرض رسائل أقدم</Button>}
 <article className={common.card} data-figma-node="21:1143"><h2>رسالة جديدة</h2><textarea aria-label="رسالة جديدة" className={styles.message} maxLength={2000} value={body} onChange={e=>setBody(e.target.value)} placeholder="أرسل استفسارك إلى الإدارة، لا إلى المرشحين" required disabled={closed||pending||locked}/><p className={common.status}>{closed?'الطلب مغلق':'—'}</p></article>
 <div className={styles.send}><Button variant="accent" type="submit" disabled={closed||pending}>{pending?'جارٍ الإرسال…':locked?'إعادة محاولة الرسالة نفسها':'إرسال رسالة'}</Button><Link href="/employer/messages">اختيار طلب آخر</Link></div>
 {notice&&<p role="status">{notice}</p>}</form></>;
}
function Organizations({identity,create}:{identity:Identity;create:boolean}){
 const q=useQuery({queryKey:['employer-organizations',identity.userId,identity.sessionId],queryFn:({signal})=>organizations(identity,signal),staleTime:0,gcTime:0,refetchOnWindowFocus:false});
 const [selected,setSelected]=useState('');
 const [saved,setSaved]=useState<OrganizationSnapshot|null>(null);
 const client=useQueryClient();
 const original=q.data?.find(x=>x.id===selected)??q.data?.[0];
 if(q.isPending||q.isFetching)return <State>جارٍ تحميل بيانات جهة العمل…</State>;
 if(q.isError)return <State error>تعذر تحميل بيانات جهة العمل. <Button onClick={()=>q.refetch()}>إعادة المحاولة</Button></State>;
 if(saved&&create)return <State>تم تسجيل جهة العمل وهي قيد المراجعة. <Link href="/employer/organizations">بيانات جهة العمل</Link> <Link href={root+'/new'}>إرسال طلب احتياج</Link></State>;
 if(!create&&!original)return <State>لا توجد جهة عمل مسجلة. <Link href="/employer/organizations/new">تسجيل جهة عمل</Link></State>;
 return <><OrganizationForm key={create?'new':original!.id+':'+original!.version} identity={identity} original={create?undefined:original} completed={x=>{setSaved(x);if(!create){setSelected(x.id);client.setQueryData<OrganizationSnapshot[]>(['employer-organizations',identity.userId,identity.sessionId],old=>(old??[]).map(o=>o.id===x.id?x:o));}void client.invalidateQueries({queryKey:['staffing-form-organizations']});}} reload={()=>{void q.refetch();}}/>
 {!create&&<div className={styles.orgTools}>{q.data!.length>1&&<label>جهة العمل <select aria-label="اختيار جهة العمل" value={original!.id} onChange={e=>{setSaved(null);setSelected(e.target.value);}}>{q.data!.map(x=><option key={x.id} value={x.id}>{x.name}</option>)}</select></label>}<Link href="/employer/organizations/new">تسجيل جهة عمل جديدة</Link>{saved?.id===original!.id&&<p role="status">تم حفظ بيانات التواصل. بانتظار إعادة المراجعة.</p>}</div>}</>;
}
function OrganizationForm({identity,original,completed,reload}:{identity:Identity;original?:OrganizationSnapshot;completed:(x:OrganizationSnapshot)=>void;reload:()=>void}){
 const [pending,setPending]=useState(false),[blocked,setBlocked]=useState(false),[notice,setNotice]=useState('');const busy=useRef(false);
 async function submit(e:FormEvent<HTMLFormElement>){e.preventDefault();if(busy.current||blocked||original?.status==='Suspended')return;
 const f=new FormData(e.currentTarget),get=(k:string)=>String(f.get(k)??'').trim();
 const input:OrganizationInput={name:get('name'),contactEmail:get('email'),contactPhone:get('phone'),city:get('city'),website:original?get('website')||null:null};
 if(!validOrganization(input)){setNotice('تحقق من البريد ورقم الهاتف الدولي والمدينة والبيانات المطلوبة.');return;}
 busy.current=true;setPending(true);setNotice('');
 try{completed(await saveOrganization(identity,input,original));}
 catch(e){if(httpStatus(e)===400)setNotice('رفضت الخدمة البيانات. راجع المدخلات.');else{setBlocked(true);setNotice('تعذر تأكيد الحفظ. راجع بيانات جهة العمل قبل إعادة الإرسال.');}}
 finally{busy.current=false;setPending(false);}
 }
 const field=(label:string,name:string,value:string,type='text',max=200,required=true)=><label className={form.field}><span className={form.label}>{label}</span><Input aria-label={label} name={name} type={type} defaultValue={value} placeholder={label} maxLength={max} required={required}/></label>;
 return <form className={form.panel} data-figma-node={original?'21:1175':'21:1252'} onSubmit={submit}><h2>البيانات المطلوبة</h2><fieldset className={form.fields} disabled={pending||blocked||original?.status==='Suspended'}>
 {field('اسم جهة العمل','name',original?.name??'')}
 {original&&field('الموقع الإلكتروني (اختياري)','website',original.website??'','url',500,false)}
 {field('رقم الهاتف','phone',original?.contactPhone??'','tel',16)}
 {field('البريد المهني','email',original?.contactEmail??'','email',254)}
 {field('المدينة','city',original?.city??'','text',120)}
 </fieldset><Button variant="accent" type="submit" className={form.submit} disabled={pending||blocked||original?.status==='Suspended'}>{pending?'جارٍ الحفظ…':original?'حفظ بيانات التواصل':'تسجيل جهة عمل'}</Button>
 {original?.status==='Suspended'&&<p role="status">جهة العمل موقوفة؛ التعديل غير متاح.</p>}
 {notice&&<p role="alert">{notice}</p>}{blocked&&(original?<Button onClick={reload}>تحديث البيانات</Button>:<Link href="/employer/organizations">مراجعة جهات العمل</Link>)}
 </form>;
}
function Notices({identity}:{identity:Identity}){
 const q=useInfiniteQuery({queryKey:['employer-notices',identity.userId,identity.sessionId],initialPageParam:null as {createdAt:string;id:string}|null,queryFn:({pageParam,signal})=>readNotices(identity,pageParam,signal),getNextPageParam:p=>p.next??undefined,staleTime:0,gcTime:0,refetchOnWindowFocus:false});
 const [search,setSearch]=useState(''),[selected,setSelected]=useState(''),[pending,setPending]=useState(false),[notice,setNotice]=useState('');
 const busy=useRef(false);
 const items=[...new Map(q.data?.pages.flatMap(p=>p.items).filter(n=>n.type.startsWith('Staffing.')&&n.applicationId===null).map(n=>[n.id,n])).values()];
 const rows=items.filter(n=>n.body.includes(search.trim()));
 const active=rows.find(n=>n.id===selected);
 async function open(n:Notice){if(busy.current)return;busy.current=true;setPending(true);setNotice('');try{if(!n.readAt)await markNotice(identity,n);await q.refetch();setNotice(n.body);}catch{setNotice('تعذر تحديث حالة الإشعار.');}finally{busy.current=false;setPending(false);}}
 return <><div className={common.toolbar}><Input aria-label="ابحث في الإشعارات" placeholder="ابحث في الإشعارات" value={search} onChange={e=>{setSearch(e.target.value);setSelected('');setNotice('');}}/><Button variant="accent" disabled={!active||pending} onClick={()=>active&&open(active)}>عرض الإشعار</Button></div>
 {q.isPending?<State>جارٍ تحميل الإشعارات…</State>:q.isError&&!q.data?<State error>تعذر تحميل الإشعارات. <Button onClick={()=>q.refetch()}>إعادة المحاولة</Button></State>:<>
 {rows.length?<section className={common.table} data-figma-node="21:1223"><div className={common.columns} aria-hidden="true"><span>الطلب</span><span>التفاصيل</span><span>الحالة</span></div>{rows.map(n=><button type="button" key={n.id} className={common.row+' '+styles.noticeRow} aria-pressed={selected===n.id} onClick={()=>{setSelected(n.id);setNotice('');}}><strong>{n.body}</strong><span>{date(n.createdAt)}</span><span>{n.readAt?'مقروء':'جديد'}</span></button>)}</section>:<State>{items.length?'لا توجد نتائج في الإشعارات المحملة.':'لا توجد إشعارات احتياج محملة.'}</State>}
 <p className={common.count}>عرض {rows.length} سجل محمّل</p>{q.hasNextPage&&<Button onClick={()=>q.fetchNextPage()} disabled={q.isFetchingNextPage}>عرض المزيد</Button>}{notice&&<State>{notice}</State>}</>}
 </>;
}
