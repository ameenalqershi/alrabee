'use client';
import {useRef,useState,type FormEvent} from 'react';
import {useQuery,useQueryClient,useMutation} from '@tanstack/react-query';
import type {ProfileResponse} from '@alrabee/api-client';
import Link from 'next/link';
import {PublicHeader} from '../public/header';
import {Button,Input} from '../primitives';
import {currentSession,httpStatus,listCvs,uploadCv} from '../../lib/web-application';
import {readProfile,saveProfile} from '../../lib/web-account';
import type {Identity} from '../../lib/candidate-collections';
import type {UploadProgress} from '../../lib/cv-upload-transport';
import panel from '../qualification/application-preview.module.css';
import styles from './account.module.css';
export function Profile(){
 const session=useQuery({queryKey:['profile-session'],queryFn:({signal})=>currentSession(signal),staleTime:0,gcTime:0,refetchOnMount:'always'});
 const s=session.data,authorized=s?.accountKind==='Candidate'&&!session.isError&&!session.isFetching;
 return <div className={panel.page} data-figma-node="1:262"><PublicHeader/><main className={panel.panel} data-figma-node="1:274"><h1>ملفك الشخصي</h1><p className={panel.subtitle}>أكمل بياناتك لتساعد إدارة الربيع في الترشيح</p>
 {session.isFetching||session.isPending?<p role="status">جارٍ التحقق من الجلسة…</p>:authorized&&s?<ProfileData key={s.userId+':'+s.sessionId} identity={{userId:s.userId,sessionId:s.sessionId}}/>:<p role="status">{s?.accountKind==='Employer'?'الملف الشخصي متاح للباحثين عن عمل فقط.':'سجّل الدخول بحساب الباحث عن عمل.'} <Link href="/login">تسجيل الدخول</Link></p>}</main>{authorized&&<nav aria-label="أقسام الملف المهني" className={styles.sectionNav}><Link href="/candidate/profile/cvs">إدارة السيرة الذاتية</Link> · <Link href="/candidate/profile/experience">الخبرات المهنية</Link> · <Link href="/candidate/profile/education">التعليم والشهادات</Link> · <Link href="/candidate/profile/preferences">المهارات وتفضيلات العمل</Link></nav>}</div>;
}
function ProfileData({identity}:{identity:Identity}){
 const key=['candidate-profile',identity.userId,identity.sessionId];
 const query=useQuery({queryKey:key,queryFn:({signal})=>readProfile(identity,signal),gcTime:0,staleTime:0,refetchOnWindowFocus:false});
 if(query.isPending)return <p role="status">جارٍ تحميل الملف الشخصي…</p>;
 if(query.isError||!query.data)return <div role="alert">تعذر تحميل الملف الشخصي <Button onClick={()=>query.refetch()}>إعادة المحاولة</Button></div>;
 return <ProfileForm key={query.data.version} identity={identity} snapshot={query.data} reload={()=>query.refetch()}/>;
}
function ProfileForm({identity,snapshot,reload}:{identity:Identity;snapshot:ProfileResponse;reload:()=>unknown}){
 const client=useQueryClient(),key=['candidate-profile',identity.userId,identity.sessionId],cvKey=['profile-cvs',identity.userId,identity.sessionId];
 const [name,setName]=useState(snapshot.displayName??'');
 const [headline,setHeadline]=useState(snapshot.headline??''),[city,setCity]=useState(snapshot.city??''),[skills,setSkills]=useState(snapshot.skills.join('، '));
 const [notice,setNotice]=useState(''),[error,setError]=useState(''),[conflict,setConflict]=useState(false),[file,setFile]=useState<File|null>(null),[progress,setProgress]=useState<UploadProgress|null>(null);
 const fileInput=useRef<HTMLInputElement|null>(null),lock=useRef(false);
 const cvs=useQuery({queryKey:cvKey,queryFn:({signal})=>listCvs(identity.userId,signal,identity.sessionId),gcTime:0,staleTime:0});
 const save=useMutation({mutationFn:()=>saveProfile(identity,snapshot,headline,city,skills===snapshot.skills.join('، ')?snapshot.skills:skills.split(/[،,]/).map(s=>s.trim()).filter(Boolean),snapshot.displayName===undefined?undefined:name),onSuccess:r=>{client.setQueryData(key,r);},onError:e=>{setConflict(httpStatus(e)===409);setError(httpStatus(e)===409?'تم تعديل الملف في جلسة أخرى. أعد تحميل النسخة الحالية قبل الحفظ.':'تعذر حفظ التعديلات، تحقق من الحقول.');},onSettled:()=>{lock.current=false;}});
 const upload=useMutation({mutationFn:()=>uploadCv(identity.userId,file!,identity.sessionId,setProgress),onSuccess:async r=>{setFile(null);if(fileInput.current)fileInput.current.value='';setNotice(r.status==='Clean'?'تم رفع السيرة واجتازت الفحص':r.status==='Quarantined'?'تم رفع السيرة وهي قيد الفحص':'السيرة مرفوضة');await client.invalidateQueries({queryKey:cvKey,exact:true});},onError:()=>setError('تعذر رفع السيرة، تحقق من ملف PDF وحجمه.'),onSettled:()=>{lock.current=false;setProgress(null);}});
 function submit(e:FormEvent){e.preventDefault();if(lock.current||conflict)return;lock.current=true;setError('');save.mutate();}
 return <form onSubmit={submit}><div className={styles.fields}>
 <Input aria-label="الاسم الكامل" placeholder="الاسم الكامل" value={name} onChange={e=>setName(e.target.value)} maxLength={160} required={snapshot.displayName!==undefined} disabled={snapshot.displayName===undefined}/>
 <Input aria-label="المسمى الوظيفي" placeholder="المسمى الوظيفي" maxLength={160} value={headline} onChange={e=>setHeadline(e.target.value)}/>
 <Input aria-label="المدينة" placeholder="المدينة" maxLength={120} value={city} onChange={e=>setCity(e.target.value)}/>
 <Input aria-label="المهارات" placeholder="المهارات" value={skills} maxLength={4100} onChange={e=>setSkills(e.target.value)}/>
 <div className={styles.cv}><Input type="file" accept=".pdf,application/pdf" aria-label="السيرة الذاتية" onChange={e=>{fileInput.current=e.currentTarget;setFile(e.target.files?.[0]??null);}} disabled={upload.isPending}/><Button disabled={!file||upload.isPending||save.isPending} onClick={()=>{if(lock.current||!file)return;lock.current=true;setError('');setNotice('');upload.mutate();}}>رفع PDF</Button></div>
 </div><Button variant="accent" type="submit" className={styles.submit} disabled={save.isPending||upload.isPending||conflict}>{save.isPending?'جارٍ الحفظ…':'حفظ التعديلات'}</Button>
 <p className={styles.notice}><Link href="/account/security">الأمان والجلسات</Link></p>
 {snapshot.version>0&&<p className={styles.notice}>النسخة المحفوظة: {snapshot.version}</p>}
 {error&&<p role="alert" className={styles.notice}>{error}</p>}{conflict&&<Button onClick={()=>reload()}>إعادة تحميل الملف (تجاهل التعديلات المحلية)</Button>}
 {upload.isPending&&<div role="status"><progress className={styles.progress} aria-label="تقدم رفع السيرة" max={progress?.total??undefined} value={progress?.total?Math.min(progress.loaded,progress.total):undefined}/> جارٍ رفع الملف والتحقق…</div>}
 {notice&&<p role="status" className={styles.notice}>{notice}</p>}{cvs.isSuccess&&<div className={styles.cvStatus}>{cvs.data.map(cv=><p key={cv.id}>{cv.name} — {cv.status==='Clean'?'مفحوصة':cv.status==='Quarantined'?'قيد الفحص':'مرفوضة'}</p>)}</div>}
 </form>;
}
