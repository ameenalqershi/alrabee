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

const detail={...job,description:'وصف الوظيفة من الخدمة\nالمهام والمسؤوليات\nتطوير التطبيقات\nالمتطلبات\nخبرة في التطوير\nالمزايا\nتدريب مستمر',canonicalPath:'/jobs/'+job.id,structuredData:{'@context':'https://schema.org','@type':'JobPosting',title:job.title,description:'Synthetic',datePosted:stamp,hiringOrganization:{'@type':'Organization',name:'Confidential'}}};
test('job detail renders only actual description and confidential employer, and saves via cookie endpoint',async({page})=>{
 await page.route('**/api/v1/jobs/'+job.id,r=>r.fulfill({json:detail}));
 await page.route('**/api/v1/web/sessions/csrf',r=>r.fulfill({json:{requestToken:'synthetic-token'}}));
 let saves=0;
 await page.route('**/api/v1/web/candidate/saved-jobs/'+job.id,r=>{saves++;expect(r.request().method()).toBe('PUT');expect(r.request().headers()['x-csrf-token']).toBe('synthetic-token');return r.fulfill({status:204});});
 await page.goto('/jobs/'+job.id);
 await expect(page.getByRole('heading',{name:job.title})).toBeVisible();
 await expect(page.getByText('جهة عمل سرية',{exact:false})).toBeVisible();
 await expect(page.getByText('MUST_NOT_RENDER')).toHaveCount(0);
 await expect(page.getByRole('heading',{name:'المهام والمسؤوليات'})).toBeVisible();
 await expect(page.getByText('تدريب مستمر',{exact:true})).toBeVisible();
 await expect(page.getByRole('link',{name:'قدّم الآن'})).toHaveAttribute('href','/jobs/'+job.id+'/apply');
 for(const width of [320,390,768,1440]){await page.setViewportSize({width,height:1024});expect(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth)).toBe(true);}
 await page.setViewportSize({width:1440,height:1024});
 for(const [node,x,y,w,h] of [['1:142',64,225,340,320],['1:150',428,225,948,680]] as const){
  const b=await page.locator('[data-figma-node="'+node+'"]').boundingBox();expect(b).not.toBeNull();
  expect(Math.abs(b!.x-x)).toBeLessThanOrEqual(1);expect(Math.abs(b!.y-y)).toBeLessThanOrEqual(1);
  expect(Math.abs(b!.width-w)).toBeLessThanOrEqual(1);expect(Math.abs(b!.height-h)).toBeLessThanOrEqual(1);
 }
 await page.getByRole('button',{name:'حفظ الوظيفة'}).click();
 await expect(page.getByRole('button',{name:'تم حفظ الوظيفة'})).toBeDisabled();
 expect(saves).toBe(1);
});
test('plain detail is not fabricated into sections; 404 and auth failure handled',async({page})=>{
 await page.route('**/api/v1/jobs/'+job.id,r=>r.fulfill({json:{...detail,description:'وصف واحد فقط'}}));
 await page.route('**/api/v1/web/sessions/csrf',r=>r.fulfill({json:{requestToken:'synthetic'}}));
 await page.route('**/api/v1/web/candidate/saved-jobs/'+job.id,r=>r.fulfill({status:401,json:{}}));
 await page.goto('/jobs/'+job.id);
 await expect(page.getByText('وصف واحد فقط')).toBeVisible();
 await expect(page.getByRole('heading',{name:'المزايا'})).toHaveCount(0);
 await page.getByRole('button',{name:'حفظ الوظيفة'}).click();
 await expect(page.getByText('سجّل الدخول لحفظ الوظيفة')).toBeVisible();
 await page.unroute('**/api/v1/jobs/'+job.id);
 await page.route('**/api/v1/jobs/'+job.id,r=>r.fulfill({status:404,json:{}}));
 await page.reload();await expect(page.getByText('هذه الوظيفة غير متاحة.')).toBeVisible();
});
