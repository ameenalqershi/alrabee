import type { JobFilters } from './public-jobs';

const modes=['OnSite','Remote','Hybrid'] as const;
const employments=['FullTime','PartTime','Contract','Internship','Temporary'] as const;
const remoteAliases=new Set(['عن بعد','عمل عن بعد','العمل عن بعد','remote']);
const normalize=(s:string)=>s.trim().replace(/[\u064b-\u065f\u0670\u0640]/g,'').replace(/[أإآٱ]/g,'ا').replace(/ى/g,'ي').toLowerCase();
const textValues=(params:URLSearchParams,key:string,max:number)=>{
 const raw=params.getAll(key);
 if(raw.length>10||raw.some(v=>v.trim().length>max||/[\p{Cc}\p{Cf}]/u.test(v)))throw new Error('قيمة غير صالحة في الفلاتر');
 return [...new Set(raw.map(v=>v.trim()).filter(Boolean))];
};
const single=(p:URLSearchParams,key:string)=>{
 const v=p.getAll(key);if(v.length>1)throw new Error('لا يمكن تكرار هذا الحقل');return v[0]?.trim()??'';
};
export function parseFilters(p:URLSearchParams):JobFilters {
 const q=single(p,'q');
 if(q&&(normalize(q).length<2||q.length>100||/[\p{Cc}\p{Cf}]/u.test(q)))throw new Error('اكتب كلمة بحث من حرفين إلى 100 حرف');
 const rawCity=textValues(p,'city',120), workMode=textValues(p,'workMode',20);
 if(rawCity.some(v=>remoteAliases.has(normalize(v)))&&!workMode.includes('Remote'))workMode.push('Remote');
 const city=rawCity.filter(v=>!remoteAliases.has(normalize(v)));
 if(workMode.length>10||workMode.some(v=>!modes.includes(v as typeof modes[number])))throw new Error('نمط العمل غير صالح');
 const employmentType=textValues(p,'employmentType',20);
 if(employmentType.some(v=>!employments.includes(v as typeof employments[number])))throw new Error('نوع الدوام غير صالح');
 const category=textValues(p,'category',120);
 const years=single(p,'experienceYears');
 if(years&&(!/^\d+$/.test(years)||Number(years)>50))throw new Error('سنوات الخبرة من 0 إلى 50');
 const since=single(p,'publishedSince');
 if(since&&(!/^\d{4}-\d{2}-\d{2}T/.test(since)||!Number.isFinite(Date.parse(since))))throw new Error('تاريخ النشر غير صالح');
 return {q:q||undefined,city:city.length?city:undefined,workMode:workMode.length?workMode as NonNullable<JobFilters['workMode']>:undefined,employmentType:employmentType.length?employmentType as NonNullable<JobFilters['employmentType']>:undefined,category:category.length?category:undefined,experienceYears:years?Number(years):undefined,publishedSince:since?new Date(since):undefined};
}
export function filtersQuery(f:JobFilters):string {
 const p=new URLSearchParams();
 if(f.q)p.set('q',f.q);
 for(const key of ['city','workMode','employmentType','category'] as const)for(const v of f[key]??[])p.append(key,v);
 if(f.experienceYears!==undefined)p.set('experienceYears',String(f.experienceYears));
 if(f.publishedSince)p.set('publishedSince',f.publishedSince.toISOString());
 return p.toString();
}
export const jobsHref=(filters:JobFilters)=>'/jobs'+(filtersQuery(filters)?'?'+filtersQuery(filters):'');
