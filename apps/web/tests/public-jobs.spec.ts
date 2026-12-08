import {test,expect} from '@playwright/test';
import {searchJobs,jobMeta,confidentialEmployer} from '../lib/public-jobs';
import type {PublicJobSummary} from '@alrabee/api-client';
const id='22222222-2222-4222-8222-222222222222';
const stamp='2026-01-01T00:00:00.123456Z';
const wire={id,title:'Developer',city:'عدن',employmentType:'FullTime',workMode:'Remote',publishedAt:stamp,expiresAt:null,category:'تقنية',minimumExperienceYears:3};
test('generated API serializes repeat parameters and preserves precise cursor',async()=>{
 const urls:URL[]=[];
 const transport:typeof fetch=async(input)=>{urls.push(new URL(String(input)));return new Response(JSON.stringify({items:[wire],next:{id,publishedAt:stamp}}),{status:200,headers:{'Content-Type':'application/json'}})};
 const filters={q:'Developer',city:['عدن','صنعاء'],workMode:['Remote','Hybrid'] as ('Remote'|'Hybrid')[],employmentType:['FullTime','Contract'] as ('FullTime'|'Contract')[],category:['تقنية','إدارة'],experienceYears:0,limit:20,publishedSince:new Date('2026-01-01T00:00:00Z')};
 const first=await searchJobs('https://example.invalid',filters,null,transport);
 await searchJobs('https://example.invalid',filters,first.next,transport);
 expect(urls[0].pathname).toBe('/api/v1/jobs');
 expect(urls[0].searchParams.getAll('city')).toEqual(filters.city);
 expect(urls[0].searchParams.getAll('workMode')).toEqual(filters.workMode);
 expect(urls[0].searchParams.getAll('employmentType')).toEqual(filters.employmentType);
 expect(urls[0].searchParams.getAll('category')).toEqual(filters.category);
 expect(urls[0].searchParams.get('experienceYears')).toBe('0');
 expect(urls[0].searchParams.has('beforeId')).toBe(false);
 expect(urls[1].searchParams.get('beforePublishedAt')).toBe(stamp);
 expect(urls[1].searchParams.get('beforeId')).toBe(id);
 expect(urls[1].searchParams.getAll('city')).toEqual(filters.city);
 expect(first.items[0].workMode).toBe('Remote');
});
test('public metadata follows confidentiality and unknown/remote scope semantics',()=>{
 const row:PublicJobSummary={...wire,workMode:'Remote',publishedAt:new Date(stamp)};
 expect(confidentialEmployer).toBe('جهة عمل سرية');
 expect(jobMeta({...row,city:''})).toBe('عن بُعد — غير مقيد بمدينة · دوام كامل');
 expect(jobMeta(row)).toBe('عدن · عن بُعد · دوام كامل');
 expect(jobMeta({...row,workMode:null})).toContain('نمط العمل غير محدد');
 expect(jobMeta({...row,workMode:'Hybrid'})).toContain('هجين');
});
test('empty page and HTTP errors stay distinguishable',async()=>{
 const empty:typeof fetch=async()=>new Response(JSON.stringify({items:[],next:null}),{status:200});
 expect(await searchJobs('https://example.invalid',{},null,empty)).toEqual({items:[],next:null});
 const error:typeof fetch=async()=>new Response('{}',{status:400});
 await expect(searchJobs('https://example.invalid',{},null,error)).rejects.toThrow();
});
