'use client';
import {useState,useRef,type ReactNode} from 'react';
import {useInfiniteQuery,useQuery,useMutation,useQueryClient} from '@tanstack/react-query';
import Link from 'next/link';
import {PublicHeader} from '../public/header';
import {Button,JobCard} from '../primitives';
import {currentSession,httpStatus} from '../../lib/web-application';
import {listApplications,listSavedJobs,removeSavedJob,statusLabels,type Identity,type AppCursor,type SavedCursor} from '../../lib/candidate-collections';
import {confidentialEmployer,jobMeta} from '../../lib/public-jobs';
import styles from './collections.module.css';
type Mode='applications'|'saved';
export function CandidateCollections({mode}:{mode:Mode}){
 const session=useQuery({queryKey:['collection-session',mode],queryFn:({signal})=>currentSession(signal),staleTime:0,gcTime:0,refetchOnMount:'always'});
 const s=session.data;
 const identity=s?.accountKind==='Candidate'&&!session.isError&&!session.isFetching?{userId:s.userId,sessionId:s.sessionId}:null;
 const title=mode==='applications'?'طلباتي':'الوظائف المحفوظة';
 const subtitle=mode==='applications'?'تابع آخر تحديثات طلبات التوظيف':'عد إلى الفرص التي تهمك في أي وقت';
 return <div className={styles.page} data-figma-node={mode==='applications'?'1:207':'1:233'}><PublicHeader/><main className={styles.main}><h1 className={styles.heading}>{title}</h1><p className={styles.subtitle}>{subtitle}</p>
 {session.isPending||session.isFetching?<State>جارٍ التحقق من الجلسة…</State>:identity?<div key={identity.userId+':'+identity.sessionId}>{mode==='applications'?<Applications identity={identity}/>:<Saved identity={identity}/>}</div>:<State>{s?.accountKind==='Employer'?'هذه الصفحة للباحثين عن عمل فقط.':httpStatus(session.error)===401?'سجّل الدخول بحساب الباحث عن عمل.':'تعذر التحقق من الجلسة.'} <Link href="/login">تسجيل الدخول</Link><Button onClick={()=>session.refetch()}>إعادة المحاولة</Button></State>}
 </main></div>;
}
function State({children,error=false}:{children:ReactNode;error?:boolean}){return <div className={styles.state} role={error?'alert':'status'}>{children}</div>}
function More({pending,error,onClick}:{pending:boolean;error:boolean;onClick:()=>void}){return <div className={styles.more}><Button disabled={pending} onClick={onClick}>{pending?'جارٍ التحميل…':error?'إعادة محاولة تحميل المزيد':'عرض المزيد'}</Button></div>}
function Applications({identity}:{identity:Identity}){
 const query=useInfiniteQuery({queryKey:['candidate-applications',identity.userId,identity.sessionId],initialPageParam:null as AppCursor|null,queryFn:({pageParam,signal})=>listApplications(identity,pageParam,signal),getNextPageParam:p=>p.next??undefined,staleTime:0,gcTime:0});
 const items=[...new Map((query.data?.pages.flatMap(p=>p.items)??[]).map(x=>[x.id,x])).values()];
 if(query.isPending)return <State>جارٍ تحميل الطلبات…</State>;
 if(query.isError&&!query.isFetchNextPageError)return <State error>تعذر تحميل الطلبات <Button onClick={()=>query.refetch()}>إعادة المحاولة</Button></State>;
 if(!items.length)return <State>لا توجد طلبات توظيف بعد. <Link href="/jobs">استكشف الوظائف</Link></State>;
 return <><section className={styles.applications} aria-label="طلبات التوظيف">{items.map(x=><article key={x.id} className={styles.application} data-figma-component="1:221"><h2><Link style={{textDecoration:"none"}} href={'/candidate/applications/'+encodeURIComponent(x.id)}>{x.availability==='Available'&&x.jobTitle?x.jobTitle:'إعلان غير متاح'}</Link></h2><p>{confidentialEmployer}</p><p className={styles.status+(x.status==='Interview'||x.status==='Accepted'?' '+styles.positive:'')}>{statusLabels[x.status]??'حالة غير معروفة'}</p></article>)}</section>{query.hasNextPage&&<More pending={query.isFetchingNextPage} error={query.isFetchNextPageError} onClick={()=>query.fetchNextPage()}/>}</>;
}
function Saved({identity}:{identity:Identity}){
 const key=['candidate-saved',identity.userId,identity.sessionId];
 const client=useQueryClient(),[notice,setNotice]=useState(''),lock=useRef(false);
 const query=useInfiniteQuery({queryKey:key,initialPageParam:null as SavedCursor|null,queryFn:({pageParam,signal})=>listSavedJobs(identity,pageParam,signal),getNextPageParam:p=>p.next??undefined,staleTime:0,gcTime:0});
 const remove=useMutation({mutationFn:(id:string)=>removeSavedJob(identity,id),onSuccess:async()=>{await client.invalidateQueries({queryKey:key,exact:true});setNotice('تم تحديث المحفوظات');},onError:()=>setNotice('تعذر إزالة الوظيفة، حاول مجدداً'),onSettled:()=>{lock.current=false;}});
 const items=[...new Map((query.data?.pages.flatMap(p=>p.items)??[]).map(x=>[x.jobId,x])).values()];
 if(query.isPending)return <State>جارٍ تحميل المحفوظات…</State>;
 if(query.isError&&!query.isFetchNextPageError)return <State error>تعذر تحميل المحفوظات <Button onClick={()=>query.refetch()}>إعادة المحاولة</Button></State>;
 if(!items.length)return <><State>لا توجد وظائف محفوظة. <Link href="/jobs">استكشف الوظائف</Link></State>{notice&&<p role="status" className={styles.notice}>{notice}</p>}</>;
 return <><section className={styles.saved} aria-label="الوظائف المحفوظة">{items.map(x=><div className={styles.savedItem} key={x.jobId}>{x.availability==='Available'&&x.job?<JobCard title={x.job.title} company={confidentialEmployer} meta={jobMeta(x.job)} href={'/jobs/'+encodeURIComponent(x.jobId)}/>:<article className={styles.unavailable}><h2>إعلان غير متاح</h2><p>لم تعد هذه الوظيفة متاحة للعرض.</p></article>}<button type="button" className={styles.remove} aria-label={'إزالة من المحفوظات: '+(x.availability==='Available'&&x.job?x.job.title:'إعلان غير متاح')} disabled={remove.isPending||query.isFetching} onClick={()=>{if(lock.current)return;lock.current=true;setNotice('');remove.mutate(x.jobId);}}>إزالة</button></div>)}</section>{notice&&<p className={styles.notice} role="status">{notice}</p>}{query.hasNextPage&&<More pending={query.isFetchingNextPage||remove.isPending} error={query.isFetchNextPageError} onClick={()=>query.fetchNextPage()}/>}</>;
}
