import {test,expect} from '@playwright/test';
const stamp='2026-01-01T00:00:00.123456Z';
const job={id:'22222222-2222-4222-8222-222222222222',title:'مهندس اختبار',city:'عدن',employmentType:'FullTime',workMode:'Remote',publishedAt:stamp,expiresAt:null,category:'تقنية',minimumExperienceYears:2,companyName:'MUST_NOT_RENDER'};
const second={...job,id:'33333333-3333-4333-8333-333333333333',title:'وظيفة ثانية',city:'',workMode:'Remote'};
test('home uses contract results, redacts organization, and maps remote search',async({page})=>{
 await page.route('**/api/v1/jobs?*',r=>r.fulfill({json:{items:[job],next:null}}));
 await page.goto('/');
 await expect(page.getByRole('heading',{name:job.title})).toBeVisible();
 await expect(page.getByText('جهة عمل سرية')).toBeVisible();
 await expect(page.getByText('MUST_NOT_RENDER')).toHaveCount(0);
 await page.getByRole('textbox',{name:'المسمى الوظيفي أو المهارة'}).fill('مهندس');
 await page.getByRole('textbox',{name:'المدينة أو العمل عن بُعد'}).fill('عن بُعد');
 await page.getByRole('button',{name:'ابحث الآن'}).click();
 await expect(page).toHaveURL(/\/jobs\?q=.*workMode=Remote/);
 expect(new URL(page.url()).searchParams.has('city')).toBe(false);
});
test('combined filters persist across pages and precise cursor is transmitted',async({page})=>{
 const requests:URL[]=[];
 await page.route('**/api/v1/jobs?*',r=>{const u=new URL(r.request().url());requests.push(u);return r.fulfill({json:u.searchParams.has('beforeId')?{items:[second],next:null}:{items:[job],next:{id:job.id,publishedAt:stamp}}});});
 await page.goto('/jobs?q=Developer&city='+encodeURIComponent('عدن')+'&workMode=Remote&workMode=Hybrid&employmentType=FullTime&category='+encodeURIComponent('تقنية')+'&experienceYears=3');
 await expect(page.getByRole('heading',{name:job.title})).toBeVisible();
 await page.getByRole('button',{name:'عرض المزيد'}).click();
 await expect(page.getByRole('heading',{name:second.title})).toBeVisible();
 const cursor=requests.find(x=>x.searchParams.has('beforeId'))!;
 expect(cursor.searchParams.get('beforePublishedAt')).toBe(stamp);
 expect(cursor.searchParams.getAll('workMode')).toEqual(['Remote','Hybrid']);
 expect(cursor.searchParams.getAll('city')).toEqual(['عدن']);
 expect(cursor.searchParams.get('experienceYears')).toBe('3');
 await page.locator('summary').filter({hasText:'الموقع'}).click();
 await page.getByRole('textbox',{name:'المدن',exact:true}).fill('عدن، صنعاء');
 await page.getByRole('button',{name:'تطبيق الفلاتر'}).click();
 await expect.poll(()=>new URL(page.url()).searchParams.getAll('city')).toEqual(['عدن','صنعاء']);
 await expect.poll(()=>requests.at(-1)?.searchParams.getAll('city')).toEqual(['عدن','صنعاء']);
 expect(requests.at(-1)?.searchParams.has('beforeId')).toBe(false);
});
test('empty and error states are distinct; retry recovers',async({page})=>{
 let count=0;
 await page.route('**/api/v1/jobs?*',r=>++count===1?r.fulfill({status:503,json:{}}):r.fulfill({json:{items:[],next:null}}));
 await page.goto('/jobs');
 await expect(page.getByRole('alert').filter({hasText:'تعذر تحميل الوظائف'})).toBeVisible();
 await page.getByRole('button',{name:'إعادة المحاولة'}).click();
 await expect(page.getByText('لا توجد وظائف مطابقة للفلاتر')).toBeVisible();
});
test('both pages fit narrow screens',async({page})=>{
 await page.route('**/api/v1/jobs?*',r=>r.fulfill({json:{items:[job],next:null}}));
 for(const path of ['/','/jobs'])for(const width of [320,390,768,1440]){
  await page.setViewportSize({width,height:1024});await page.goto(path);
  await expect(page.getByRole('heading',{name:job.title})).toBeVisible();
  expect(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth)).toBe(true);
 }
});
