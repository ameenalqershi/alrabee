'use client';
import {useState,type FormEvent} from 'react';
import {useRouter} from 'next/navigation';
import {useQuery} from '@tanstack/react-query';
import Link from 'next/link';
import {Button,Input,JobCard} from '../primitives';
import {PublicHeader} from './header';
import {confidentialEmployer,jobMeta,searchJobs} from '../../lib/public-jobs';
import {jobsHref,parseFilters} from '../../lib/job-filters';
import styles from './home.module.css';
const categories=['تقنية','محاسبة','تسويق','تصميم','إدارة'];
export function Home(){
 const router=useRouter(),[error,setError]=useState('');
 const latest=useQuery({queryKey:['public-jobs','latest',3],queryFn:({signal})=>searchJobs(process.env.NEXT_PUBLIC_API_BASE_URL??'',{limit:3},null,undefined,signal)});
 function submit(e:FormEvent<HTMLFormElement>){e.preventDefault();try{const form=new FormData(e.currentTarget);const p=new URLSearchParams();for(const [k,v] of form.entries())if(typeof v==='string')p.append(k,v);setError('');router.push(jobsHref(parseFilters(p)));}catch(e){setError(e instanceof Error?e.message:'تعذر البحث');}}
 return <div className={styles.page} data-figma-node="1:15"><PublicHeader/><main className={styles.main}>
 <section className={styles.hero}><div className={styles.graphic} aria-hidden="true"><div className={styles.inset}><span className={styles.graphicNumber}>01</span><span className={styles.graphicLabel}>فرصتك القادمة</span></div></div>
 <div className={styles.heroContent}><h1>طموحك بلا حدود.</h1><p>اكتشف فرص العمل المناسبة لك، وابدأ رحلتك المهنية اليوم.</p>
 <form className={styles.search} onSubmit={submit}><Input name="q" aria-label="المسمى الوظيفي أو المهارة" placeholder="المسمى الوظيفي أو المهارة" maxLength={100}/><Input name="city" aria-label="المدينة أو العمل عن بُعد" placeholder="المدينة أو العمل عن بُعد" maxLength={120}/><Button variant="accent" type="submit">ابحث الآن</Button></form>{error&&<div role="alert" style={{color:'white',marginTop:8}}>{error}</div>}</div></section>
 <section className={styles.latest}><h2>أحدث الوظائف</h2><p>فرص مختارة تناسب طموحك</p>
 {latest.isPending?<div className={styles.state} role="status">جارٍ تحميل الوظائف…</div>:latest.isError?<div className={styles.state} role="alert">تعذر تحميل الوظائف <Button onClick={()=>latest.refetch()}>إعادة المحاولة</Button></div>:!latest.data.items.length?<div className={styles.state} role="status">لا توجد وظائف متاحة حالياً</div>:<div className={styles.jobs}>{latest.data.items.map(job=><JobCard key={job.id} title={job.title} company={confidentialEmployer} meta={jobMeta(job)} href={'/jobs/'+encodeURIComponent(job.id)}/>)}</div>}</section>
 <section className={styles.categories}><h2>استكشف حسب التخصص</h2><div className={styles.chips}>{categories.map(category=><Link key={category} className={category==='تقنية'?styles.selected:''} href={jobsHref({category:[category]})}>{category}</Link>)}</div></section>
 <section className={styles.banner}><div><h2>هل تبحث عن مواهب جديدة؟</h2><p>أرسل احتياجك الوظيفي إلى إدارة الربيع لتتولى النشر والتوظيف.</p></div><Link className={styles.darkLink} href="/employer/staffing-requests/new">أرسل احتياجك الوظيفي</Link></section>
 </main></div>;
}
