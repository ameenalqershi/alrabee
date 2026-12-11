'use client';
import {useState,type ReactNode} from 'react';
import {useInfiniteQuery,useQuery} from '@tanstack/react-query';
import Link from 'next/link';
import {Brand,Button,Input} from '../primitives';
import {currentSession,httpStatus} from '../../lib/web-application';
import {listStaffing,readStaffing,staffingMeta,staffingStatus} from '../../lib/employer-staffing';
import type {Identity} from '../../lib/candidate-collections';
import styles from './staffing.module.css';
const root='/employer/staffing-requests';
function State({children,error=false}:{children:ReactNode;error?:boolean}){return <div className={styles.state} role={error?'alert':'status'}>{children}</div>;}
export function StaffingRequests({id}:{id?:string}){
 const session=useQuery({queryKey:['employer-staffing-session',id??'list'],queryFn:({signal})=>currentSession(signal),staleTime:0,gcTime:0,refetchOnMount:'always'});
 const s=session.data;
 const identity=s?.accountKind==='Employer'&&!session.isFetching&&!session.isError?{userId:s.userId,sessionId:s.sessionId}:null;
 return <div className={styles.page} data-figma-node={id?'21:961':'21:871'}>
 <header className={styles.header}><Link href="/" aria-label="الربيع — الرئيسية"><Brand/></Link><strong>طلبات أصحاب العمل / الربيع</strong><Link className={styles.account} href="/account/security">حسابي</Link></header>
 <div className={styles.layout}><aside className={styles.sidebar}><h2>طلبات أصحاب العمل</h2><nav aria-label="طلبات أصحاب العمل"><Link href={root} aria-current={id?'location':'page'}>طلباتي</Link>{['طلب احتياج جديد','التواصل مع الإدارة','بيانات جهة العمل','الإشعارات'].map(label=><span key={label} aria-disabled="true" title="قيد التطوير">{label}</span>)}</nav><Link className={styles.sessionLink} href="/account/security">إدارة الجلسات</Link></aside>
 <main className={styles.main}><h1>{id?'تفاصيل الاحتياج':'طلباتي'}</h1>
 {session.isPending||session.isFetching?<State>جارٍ التحقق من الجلسة…</State>:identity?<div key={identity.userId+':'+identity.sessionId}>{id?<Details identity={identity} id={id}/>:<Requests identity={identity}/>}</div>:<State error>{s?.accountKind==='Candidate'?'هذه الصفحة لأصحاب العمل فقط.':httpStatus(session.error)===401?'سجّل الدخول بحساب صاحب عمل.':'تعذر التحقق من الجلسة.'} <Link href="/login">تسجيل الدخول</Link> <Button onClick={()=>session.refetch()}>إعادة المحاولة</Button></State>}
 </main></div></div>;
}
function Requests({identity}:{identity:Identity}){
 const [search,setSearch]=useState('');
 const q=useInfiniteQuery({queryKey:['employer-staffing',identity.userId,identity.sessionId],initialPageParam:null as string|null,queryFn:({pageParam,signal})=>listStaffing(identity,pageParam,signal),getNextPageParam:p=>p.next??undefined,staleTime:0,gcTime:0});
 const items=[...new Map((q.data?.pages.flatMap(p=>p.items)??[]).map(x=>[x.id,x])).values()];
 const term=search.trim().toLocaleLowerCase();
 const visible=items.filter(x=>[x.title,x.city,x.id,staffingStatus[x.status]].some(v=>v?.toLocaleLowerCase().includes(term)));
 return <><p className={styles.subtitle}>أرسل احتياجك الوظيفي إلى إدارة الربيع وتابع مراجعته</p><div className={styles.toolbar}><Input aria-label="ابحث في طلباتي" placeholder="ابحث في طلباتي" value={search} onChange={e=>setSearch(e.target.value)}/><Button variant="accent" disabled title="WEB-12 قيد التطوير">طلب احتياج جديد</Button></div>
 {q.isPending?<State>جارٍ تحميل الطلبات…</State>:q.isError&&!q.isFetchNextPageError?<State error>تعذر تحميل الطلبات. <Button onClick={()=>q.refetch()}>إعادة المحاولة</Button></State>:<>
 {visible.length?<section className={styles.table} data-figma-node="21:900" aria-label="طلبات الاحتياج"><div className={styles.columns} aria-hidden="true"><span>الطلب</span><span>التفاصيل</span><span>الحالة</span></div>{visible.map(x=><Link className={styles.row} key={x.id} href={root+'/'+encodeURIComponent(x.id)}><strong>{x.title}</strong><span>{staffingMeta(x)}</span><span>{staffingStatus[x.status]??'حالة غير معروفة'}</span></Link>)}</section>:<State>{items.length?'لا توجد نتائج في الطلبات المحملة.':'لا توجد طلبات احتياج بعد.'}</State>}
 <p className={styles.count} role="status">عرض {visible.length} من {items.length} سجل محمّل</p>
 {q.hasNextPage&&<Button disabled={q.isFetchingNextPage} onClick={()=>q.fetchNextPage()}>{q.isFetchingNextPage?'جارٍ التحميل…':q.isFetchNextPageError?'إعادة محاولة تحميل المزيد':'عرض المزيد'}</Button>}</>}
 </>;
}
function Details({identity,id}:{identity:Identity;id:string}){
 const valid=/^[0-9a-f]{8}-(?:[0-9a-f]{4}-){3}[0-9a-f]{12}$/i.test(id);
 const q=useQuery({queryKey:['employer-staffing-detail',identity.userId,identity.sessionId,id],queryFn:({signal})=>readStaffing(identity,id,signal),enabled:valid,staleTime:0,gcTime:0});
 if(!valid)return <State error>الطلب غير متاح. <Link href={root}>العودة إلى طلباتي</Link></State>;
 if(q.isPending)return <State>جارٍ تحميل التفاصيل…</State>;
 if(q.isError){const code=httpStatus(q.error);return <State error>{code===403||code===404?'الطلب غير متاح.':'تعذر تحميل التفاصيل.'} <Link href={root}>العودة إلى طلباتي</Link>{code!==403&&code!==404&&<Button onClick={()=>q.refetch()}>إعادة المحاولة</Button>}</State>;}
 const x=q.data;
 return <><p className={styles.subtitle}>{x.title}</p><div className={styles.details}>
 <article className={styles.card} data-figma-node="21:986"><h2>تفاصيل الاحتياج</h2><p>{staffingMeta(x)}</p><p className={styles.status}>{staffingStatus[x.status]??'حالة غير معروفة'}</p></article>
 <article className={styles.card} data-figma-node="21:991"><h2>آخر تحديث من الإدارة</h2><p>{x.clarificationMessage||'لا توجد رسالة استكمال متاحة.'}</p><p className={styles.status}>{Number.isFinite(x.updatedAt?.getTime())?new Intl.DateTimeFormat('ar',{dateStyle:'medium',timeZone:'Asia/Aden'}).format(x.updatedAt):'—'}</p></article>
 <article className={styles.card} data-figma-node="21:996"><h2>الخطوة التالية</h2><p>{x.status==='NeedsInformation'?'طلبت الإدارة استكمال المعلومات.':x.status==='Approved'?'تم اعتماد الاحتياج؛ إدارة الربيع تتولى الإعلان.':x.status==='Rejected'||x.status==='Cancelled'?'انتهت مراجعة هذا الطلب.':'تابع حالة طلبك لدى إدارة الربيع.'}</p><p className={styles.status}>—</p></article>
 </div><div className={styles.detailActions}><Button variant="accent" disabled title="WEB-13 قيد التطوير">التواصل بشأن الطلب</Button><Link className={styles.back} href={root}>العودة إلى طلباتي</Link></div><details className={styles.requirementDetails}><summary>المتطلبات</summary><p className={styles.requirements}>{x.requirements}</p></details></>;
}
