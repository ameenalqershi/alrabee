'use client';
import {useState,type FormEvent} from 'react';
import {useRouter} from 'next/navigation';
import {useInfiniteQuery} from '@tanstack/react-query';
import {PublicHeader} from './header';
import {Button,Input,JobCard} from '../primitives';
import {searchJobs,jobMeta,confidentialEmployer,type JobCursor,type JobFilters} from '../../lib/public-jobs';
import {parseFilters,filtersQuery,jobsHref} from '../../lib/job-filters';
import styles from './jobs.module.css';
const modes=[['OnSite','حضوري'],['Remote','عن بُعد'],['Hybrid','هجين']] as const;
const employments=[['FullTime','دوام كامل'],['PartTime','دوام جزئي'],['Contract','عقد'],['Internship','تدريب'],['Temporary','مؤقت']] as const;
function Choices({name,label,values,selected=[]}:{name:string;label:string;values:readonly (readonly [string,string])[];selected?:string[]}){
 return <details className={styles.filterControl}><summary>{label}{selected.length?' ('+selected.length+')':''}</summary>{values.map(([value,text])=><label key={value}><input type="checkbox" name={name} value={value} defaultChecked={selected.includes(value)}/>{text}</label>)}</details>;
}
function splitValues(value:FormDataEntryValue|null){return typeof value==='string'?value.split(/[،,]/).map(v=>v.trim()).filter(Boolean):[]}
export function Jobs({initialQuery}:{initialQuery:string}){
 const router=useRouter(),[error,setError]=useState('');
 let filters:JobFilters={},initialError='';try{filters=parseFilters(new URLSearchParams(initialQuery))}catch(e){initialError=e instanceof Error?e.message:'الفلاتر غير صالحة'}
 const query=useInfiniteQuery({queryKey:['public-jobs',filtersQuery(filters)],enabled:!initialError,initialPageParam:null as JobCursor|null,queryFn:({pageParam,signal})=>searchJobs(process.env.NEXT_PUBLIC_API_BASE_URL??'',{...filters,limit:20},pageParam,undefined,signal),getNextPageParam:last=>last.next??undefined});
 const items=[...new Map((query.data?.pages.flatMap(p=>p.items)??[]).map(j=>[j.id,j])).values()];
 function apply(e:FormEvent<HTMLFormElement>,sidebar:boolean){e.preventDefault();try{const form=new FormData(e.currentTarget),p=new URLSearchParams(filtersQuery(filters));
 if(sidebar){for(const k of ['city','workMode','employmentType','category','experienceYears','publishedSince'])p.delete(k);
 for(const k of ['city','category'])for(const v of splitValues(form.get(k)))p.append(k,v);
 for(const k of ['workMode','employmentType'])for(const v of form.getAll(k))if(typeof v==='string')p.append(k,v);
 const years=String(form.get('experienceYears')??'');if(years)p.set('experienceYears',years);
 const date=String(form.get('publishedSince')??'');if(date)p.set('publishedSince',filters.publishedSince?.toISOString().slice(0,10)===date?filters.publishedSince.toISOString():new Date(date+'T00:00:00Z').toISOString());
 }else{p.delete('q');p.delete('city');const q=String(form.get('q')??'').trim();if(q)p.set('q',q);for(const v of splitValues(form.get('city')))p.append('city',v);}
 const next=parseFilters(p);setError('');router.push(jobsHref(next));
 }catch(e){setError(e instanceof Error?e.message:'تعذر تطبيق الفلاتر');}}
 return <div className={styles.page} data-figma-node="1:73"><PublicHeader/><main className={styles.main}><h1 className={styles.heading}>استكشف الوظائف</h1><p className={styles.subtitle}>ابحث حسب المجال والموقع ونوع العمل</p>
 <form className={styles.search} key={'search:'+initialQuery} onSubmit={e=>apply(e,false)}><Input name="q" placeholder="المسمى الوظيفي" aria-label="المسمى الوظيفي" defaultValue={filters.q??''} maxLength={100}/><Input name="city" placeholder="المدينة أو عن بُعد" aria-label="المدينة أو عن بُعد" defaultValue={(filters.city??[]).join('، ')} maxLength={1210}/><Button variant="accent" type="submit">بحث</Button></form>
 {(error||initialError)&&<p role="alert" className={styles.error}>{error||initialError}</p>}
 <div className={styles.content}><form key={'filters:'+initialQuery} className={styles.filters} onSubmit={e=>apply(e,true)}><h2>تصفية النتائج</h2>
 <details className={styles.filterControl}><summary>الموقع{filters.city?.length||filters.workMode?.length?' •':''}</summary><label className={styles.field}>المدن (افصل بينها بفاصلة)<Input name="city" defaultValue={(filters.city??[]).join('، ')} aria-label="المدن"/></label><span>نمط العمل</span>{modes.map(([v,t])=><label key={v}><input type="checkbox" name="workMode" value={v} defaultChecked={filters.workMode?.includes(v)}/>{t}</label>)}</details>
 <Choices name="employmentType" label="نوع الدوام" values={employments} selected={filters.employmentType}/>
 <details className={styles.filterControl}><summary>المجال{filters.category?.length?' ('+filters.category.length+')':''}</summary><label className={styles.field}>التخصصات (افصل بينها بفاصلة)<Input name="category" defaultValue={(filters.category??[]).join('، ')} aria-label="التخصصات"/></label></details>
 <label className={styles.field}><input type="number" name="experienceYears" min={0} max={50} step={1} placeholder="مستوى الخبرة" aria-label="مستوى الخبرة بالسنوات" defaultValue={filters.experienceYears}/></label>
 <label className={styles.field}><input name="publishedSince" type="text" placeholder="تاريخ النشر" aria-label="تاريخ النشر من" onFocus={e=>{e.currentTarget.type='date'}} defaultValue={filters.publishedSince?.toISOString().slice(0,10)}/></label>
 <Button className={styles.apply} type="submit">تطبيق الفلاتر</Button></form>
 <section aria-label="نتائج الوظائف"><p className={styles.resultCount} aria-live="polite">{query.isSuccess?'عرض '+items.length.toLocaleString('ar')+' وظائف متاحة':''}</p>
 {initialError?<div className={styles.state}>صحح الفلاتر وأعد البحث.</div>:query.isPending?<div className={styles.state} role="status">جارٍ تحميل الوظائف…</div>:query.isError&&!items.length?<div className={styles.state} role="alert">تعذر تحميل الوظائف <Button onClick={()=>query.refetch()}>إعادة المحاولة</Button></div>:!items.length?<div className={styles.state} role="status">لا توجد وظائف مطابقة للفلاتر</div>:<><div className={styles.results}>{items.map(job=><JobCard key={job.id} title={job.title} company={confidentialEmployer} meta={jobMeta(job)} href={'/jobs/'+encodeURIComponent(job.id)}/>)}</div>{query.hasNextPage&&<div className={styles.more}><Button disabled={query.isFetchingNextPage} onClick={()=>query.fetchNextPage()}>{query.isFetchingNextPage?'جارٍ التحميل…':query.isFetchNextPageError?'إعادة محاولة تحميل المزيد':'عرض المزيد'}</Button></div>}</>}
 </section></div></main></div>;
}
