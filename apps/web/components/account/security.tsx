'use client';
import {useRef,useState} from 'react';
import {useRouter} from 'next/navigation';
import {useQuery,useMutation,useQueryClient} from '@tanstack/react-query';
import Link from 'next/link';
import type {SessionResponse} from '@alrabee/api-client';
import {Brand,Button} from '../primitives';
import {currentSession} from '../../lib/web-application';
import {readSessions,endOtherSession,endOtherSessions,signOut} from '../../lib/account-sessions';
import styles from './security.module.css';
export function Security(){
 const session=useQuery({queryKey:['account-security-current'],queryFn:({signal})=>currentSession(signal),staleTime:0,gcTime:0,refetchOnMount:'always'});
 const identity=session.isSuccess&&!session.isFetching&&!session.isError?session.data:null;
 return <div className={styles.page} data-figma-node="14:5076"><header className={styles.header}><Link href="/" aria-label="الربيع"><Brand/></Link><span>الحساب والمساعدة / الربيع</span><Link className={styles.account} href={identity?.accountKind==='Candidate'?'/candidate/profile':'/account/security'}>حسابي</Link></header><div className={styles.layout}>
 {identity?<SecurityData key={identity.userId+':'+identity.sessionId} identity={identity}/>:<><aside className={styles.sidebar}><h2>الحساب والمساعدة</h2><Link href="/">الرئيسية</Link><Link href="/jobs">الوظائف</Link></aside><main className={styles.main}><h1>الأمان والجلسات</h1><p className={styles.subtitle}>إدارة دخولك إلى الربيع</p><p role="status">{session.isPending||session.isFetching?'جارٍ التحقق من الجلسة…':'سجّل الدخول لإدارة جلساتك.'} <Link href="/login">تسجيل الدخول</Link></p></main></>}
 </div></div>;
}
function SecurityData({identity}:{identity:SessionResponse}){
 const router=useRouter(),client=useQueryClient(),key=['owned-sessions',identity.userId,identity.sessionId];
 const query=useQuery({queryKey:key,queryFn:({signal})=>readSessions(identity,signal),gcTime:0,staleTime:0});
 const [notice,setNotice]=useState(''),lock=useRef(false);
 const action=useMutation({mutationFn:(target:{kind:'one';id:string}|{kind:'others'}|{kind:'logout'})=>target.kind==='one'?endOtherSession(identity,target.id):target.kind==='others'?endOtherSessions(identity):signOut(identity),
 onSuccess:async(_,target)=>{if(target.kind==='logout'){await client.cancelQueries();client.clear();router.replace('/login');router.refresh();}else{await client.invalidateQueries({queryKey:key,exact:true});setNotice('تم تحديث قائمة الجلسات.');}},
 onError:async()=>{setNotice('تعذر إكمال العملية. راجع قائمة الجلسات قبل المحاولة مجدداً.');await client.invalidateQueries({queryKey:key,exact:true});},onSettled:()=>{lock.current=false;}});
 function run(target:Parameters<typeof action.mutate>[0]){if(lock.current)return;lock.current=true;setNotice('');action.mutate(target);}
 const sessions=[...(query.data??[])].sort((a,b)=>Number(b.sessionId===identity.sessionId)-Number(a.sessionId===identity.sessionId));
 const date=(d:Date)=>new Intl.DateTimeFormat('ar',{dateStyle:'medium',timeStyle:'short',timeZone:'Asia/Aden'}).format(d);
 return <><aside className={styles.sidebar}><h2>الحساب والمساعدة</h2><Link href="/">الرئيسية</Link><Link href="/jobs">الوظائف</Link><Link aria-current="page" href={identity.accountKind==='Candidate'?'/candidate/profile':'/account/security'}>الحساب</Link><Link href="/confirm-email">المساعدة</Link><button className={styles.logout} disabled={action.isPending} onClick={()=>run({kind:'logout'})}>تسجيل الخروج</button></aside>
 <main className={styles.main}><h1>الأمان والجلسات</h1><p className={styles.subtitle}>إدارة دخولك إلى الربيع</p><nav className={styles.tabs} aria-label="الحساب والأمان"><Link href={identity.accountKind==='Candidate'?'/candidate/profile':'/account/security'}>الحساب</Link><Link className={styles.selected} href="/account/security">الأجهزة</Link><Link href="#password-status">كلمة المرور</Link></nav>
 {query.isPending?<p role="status">جارٍ تحميل الجلسات…</p>:query.isError?<p role="alert">تعذر تحميل الجلسات <Button onClick={()=>query.refetch()}>إعادة المحاولة</Button></p>:<div className={styles.cards}>{sessions.map(s=><article key={s.sessionId} className={styles.card} data-current={s.sessionId===identity.sessionId}><h2>{s.sessionId===identity.sessionId?'الجلسة الحالية':'جلسة أخرى'}</h2><p>تنتهي الجلسة: {date(s.expiresAt)}</p><p className={styles.status}>نشطة</p>{s.sessionId!==identity.sessionId&&<button className={styles.remove} disabled={action.isPending} onClick={()=>run({kind:'one',id:s.sessionId})}>إنهاء هذه الجلسة</button>}</article>)}
 <article className={styles.card} id="password-status"><h2>تغيير كلمة المرور</h2><p>حماية الحساب</p><p className={styles.notice}>مسار استعادة كلمة المرور لم يُفعّل بعد.</p></article></div>}
 {query.isSuccess&&<Button variant="accent" className={styles.end} disabled={action.isPending||!sessions.some(s=>s.sessionId!==identity.sessionId)} onClick={()=>run({kind:'others'})}>إنهاء الجلسات الأخرى</Button>}
 {notice&&<p role="status" className={styles.notice}>{notice}</p>}</main></>;
}
