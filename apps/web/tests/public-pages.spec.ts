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

const cvId='44444444-4444-4444-8444-444444444444';
const candidate={sessionId:'55555555-5555-4555-8555-555555555555',userId:'66666666-6666-4666-8666-666666666666',accountKind:'Candidate',accessExpiresAt:'2027-01-01T00:00:00Z',expiresAt:'2027-01-01T00:00:00Z'};
const cv={id:cvId,name:'synthetic.pdf',sizeBytes:100,status:'Clean',createdAt:stamp};
const receipt={id:'77777777-7777-4777-8777-777777777777',jobId:job.id,submittedAt:stamp};
test('application requires clean CV and explicit consent; server receipt alone confirms',async({page})=>{
 await page.route('**/api/v1/jobs/'+job.id,r=>r.fulfill({json:detail}));
 await page.route('**/api/v1/web/sessions/current',r=>r.fulfill({json:candidate}));
 await page.route('**/api/v1/web/candidate/cvs',r=>r.fulfill({json:[cv,{...cv,id:'88888888-8888-4888-8888-888888888888',name:'pending.pdf',status:'Quarantined'}]}));
 await page.route('**/api/v1/web/sessions/csrf',r=>r.fulfill({json:{requestToken:'synthetic-csrf'}}));
 let posts=0;
 await page.route('**/api/v1/web/candidate/jobs/'+job.id+'/applications',r=>{posts++;expect(r.request().method()).toBe('POST');expect(r.request().headers()['x-csrf-token']).toBe('synthetic-csrf');expect(r.request().postDataJSON()).toEqual({documentId:cvId,coverLetter:'رسالة اختبار',consentVersion:'cv-sharing-v1'});return r.fulfill({status:201,json:receipt});});
 await page.goto('/jobs/'+job.id+'/apply');
 await expect(page.getByRole('heading',{name:'قدّم على الوظيفة'})).toBeVisible();
 const select=page.getByRole('combobox',{name:'السيرة الذاتية PDF'});
 await expect(select.locator('option').filter({hasText:'pending.pdf'})).toBeDisabled();
 await select.selectOption(cvId);
 await page.evaluate(()=>document.fonts.ready);
 const panel=await page.locator('[data-figma-node="1:171"]').boundingBox();expect(panel).not.toBeNull();expect(panel!.x).toBe(370);expect(panel!.y).toBe(126);expect(panel!.width).toBe(700);expect(panel!.height).toBe(760);
 const consent=page.getByRole('checkbox');await expect(consent).not.toBeChecked();
 await expect(page.getByRole('button',{name:'إرسال الطلب'})).toBeDisabled();
 await page.getByRole('textbox',{name:'رسالة تعريفية (اختياري)'}).fill('رسالة اختبار');
 await consent.check();
 expect(posts).toBe(0);
 await page.getByRole('button',{name:'إرسال الطلب'}).click();
 await expect(page.getByRole('heading',{name:'تم إرسال طلبك بنجاح'})).toBeVisible();expect(posts).toBe(1);
 const b=await page.locator('[data-figma-node="1:198"]').boundingBox();expect(b).not.toBeNull();expect(b!.width).toBe(700);expect(b!.height).toBe(480);
 await page.reload();await expect(page.getByRole('heading',{name:'تم إرسال طلبك بنجاح'})).toHaveCount(0);
});
test('submission transient failure retries the exact same payload and does not falsely confirm',async({page})=>{
 await page.route('**/api/v1/jobs/'+job.id,r=>r.fulfill({json:detail}));
 await page.route('**/api/v1/web/sessions/current',r=>r.fulfill({json:candidate}));
 await page.route('**/api/v1/web/candidate/cvs',r=>r.fulfill({json:[cv]}));
 await page.route('**/api/v1/web/sessions/csrf',r=>r.fulfill({json:{requestToken:'synthetic'}}));
 const payloads:unknown[]=[];
 await page.route('**/api/v1/web/candidate/jobs/'+job.id+'/applications',r=>{payloads.push(r.request().postDataJSON());return payloads.length===1?r.fulfill({status:503,json:{}}):r.fulfill({status:200,json:receipt});});
 await page.goto('/jobs/'+job.id+'/apply');
 await page.getByRole('combobox',{name:'السيرة الذاتية PDF'}).selectOption(cvId);
 await page.getByRole('checkbox').check();
 await page.getByRole('button',{name:'إرسال الطلب'}).click();
 await expect(page.getByText('الخدمة غير متاحة مؤقتاً. أعد المحاولة بالبيانات نفسها.')).toBeVisible();
 await expect(page.getByRole('heading',{name:'تم إرسال طلبك بنجاح'})).toHaveCount(0);
 await expect(page.getByRole('combobox')).toBeDisabled();
 await page.getByRole('button',{name:'إعادة إرسال الطلب نفسه'}).click();
 await expect(page.getByRole('heading',{name:'تم إرسال طلبك بنجاح'})).toBeVisible();
 expect(payloads).toHaveLength(2);expect(payloads[1]).toEqual(payloads[0]);
});
test('employer and anonymous cannot access candidate application controls',async({page})=>{
 await page.route('**/api/v1/jobs/'+job.id,r=>r.fulfill({json:detail}));
 await page.route('**/api/v1/web/sessions/current',r=>r.fulfill({json:{...candidate,accountKind:'Employer'}}));
 await page.goto('/jobs/'+job.id+'/apply');await expect(page.getByText('التقديم متاح للباحثين عن عمل فقط.')).toBeVisible();await expect(page.getByRole('checkbox')).toHaveCount(0);
 await page.unroute('**/api/v1/web/sessions/current');
 await page.route('**/api/v1/web/sessions/current',r=>r.fulfill({status:401,json:{}}));
 await page.reload();await expect(page.getByText('سجّل الدخول بحساب الباحث عن عمل.')).toBeVisible();await expect(page.getByRole('button',{name:'إرسال الطلب'})).toHaveCount(0);
});
test('PDF upload uses raw body, encoded name, and quarantine cannot be selected',async({page})=>{
 await page.route('**/api/v1/jobs/'+job.id,r=>r.fulfill({json:detail}));
 await page.route('**/api/v1/web/sessions/current',r=>r.fulfill({json:candidate}));
 await page.route('**/api/v1/web/sessions/csrf',r=>r.fulfill({json:{requestToken:'synthetic'}}));
 let uploaded=false;let release!:()=>void;const gate=new Promise<void>(resolve=>{release=resolve});
 await page.route('**/api/v1/web/candidate/cvs',async r=>{
  if(r.request().method()==='POST'){
   expect(r.request().headers()['content-type']).toBe('application/pdf');expect(r.request().headers()['x-file-name']).toBe(encodeURIComponent('اختبار.pdf'));expect(r.request().postData()).toBe('%PDF-1.4 synthetic');uploaded=true;await gate;return r.fulfill({status:201,json:{...cv,name:'اختبار.pdf',status:'Quarantined'}});
  }return r.fulfill({json:uploaded?[{...cv,name:'اختبار.pdf',status:'Quarantined'}]:[]});
 });
 await page.goto('/jobs/'+job.id+'/apply');
 await page.getByLabel('رفع سيرة ذاتية PDF').setInputFiles({name:'اختبار.pdf',mimeType:'application/pdf',buffer:Buffer.from('%PDF-1.4 synthetic')});
 await page.getByRole('button',{name:'رفع PDF'}).click();
 try{
  await expect(page.getByRole('progressbar',{name:'تقدم نقل السيرة الذاتية'})).toBeVisible();
  await expect(page.getByRole('button',{name:'جارٍ الرفع…'})).toBeDisabled();
  await expect(page.getByText('السيرة قيد الفحص، لا يمكن التقديم بها الآن')).toHaveCount(0);
  await expect.poll(()=>uploaded).toBe(true);
 }finally{release();}
 await expect(page.getByText('السيرة قيد الفحص، لا يمكن التقديم بها الآن')).toBeVisible();
 await expect(page.getByRole('combobox').locator('option').filter({hasText:'اختبار.pdf'})).toBeDisabled();
 await expect(page.getByRole('button',{name:'إرسال الطلب'})).toBeDisabled();expect(uploaded).toBe(true);
 await expect(page.getByLabel('رفع سيرة ذاتية PDF')).toHaveValue('');
 for(const width of [320,390,768,1440]){await page.setViewportSize({width,height:1024});expect(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth)).toBe(true);}
});

test('application rejects changed session after CSRF acquisition and never posts',async({page})=>{
 await page.route('**/api/v1/jobs/'+job.id,r=>r.fulfill({json:detail}));
 let changed=false,posts=0;
 await page.route('**/api/v1/web/sessions/current',r=>r.fulfill({json:changed?{...candidate,userId:'99999999-9999-4999-8999-999999999999',sessionId:'99999999-9999-4999-8999-999999999998'}:candidate}));
 await page.route('**/api/v1/web/candidate/cvs',r=>r.fulfill({json:[cv]}));
 await page.route('**/api/v1/web/sessions/csrf',r=>{changed=true;return r.fulfill({json:{requestToken:'synthetic'}});});
 await page.route('**/api/v1/web/candidate/jobs/'+job.id+'/applications',r=>{posts++;return r.fulfill({status:201,json:receipt});});
 await page.goto('/jobs/'+job.id+'/apply');
 await page.getByRole('combobox',{name:'السيرة الذاتية PDF'}).selectOption(cvId);
 await page.getByRole('checkbox').check();
 await page.getByRole('button',{name:'إرسال الطلب'}).click();
 await expect(page.getByText('تعذر إتمام العملية. تحقق من الجلسة وأعد المحاولة.')).toBeVisible();
 expect(posts).toBe(0);
 await expect(page.getByRole('heading',{name:'تم إرسال طلبك بنجاح'})).toHaveCount(0);
});
test('definitive 400 unlocks form, requires renewed consent, and malformed receipt never confirms',async({page})=>{
 await page.route('**/api/v1/jobs/'+job.id,r=>r.fulfill({json:detail}));
 await page.route('**/api/v1/web/sessions/current',r=>r.fulfill({json:candidate}));
 await page.route('**/api/v1/web/candidate/cvs',r=>r.fulfill({json:[cv]}));
 await page.route('**/api/v1/web/sessions/csrf',r=>r.fulfill({json:{requestToken:'synthetic'}}));
 let posts=0;
 await page.route('**/api/v1/web/candidate/jobs/'+job.id+'/applications',r=>++posts===1?r.fulfill({status:400,json:{}}):r.fulfill({status:201,json:{...receipt,jobId:'wrong'}}));
 await page.goto('/jobs/'+job.id+'/apply');
 await page.getByRole('combobox').selectOption(cvId);
 await page.getByRole('checkbox').check();
 await page.getByRole('button',{name:'إرسال الطلب'}).click();
 await expect(page.getByText('تحقق من البيانات المدخلة.')).toBeVisible();
 await expect(page.getByRole('checkbox')).not.toBeChecked();
 await expect(page.getByRole('combobox')).toBeEnabled();
 await page.getByRole('checkbox').check();
 await page.getByRole('button',{name:'إرسال الطلب'}).click();
 await expect(page.getByText('تعذر إتمام العملية. تحقق من الجلسة وأعد المحاولة.')).toBeVisible();
 await expect(page.getByRole('heading',{name:'تم إرسال طلبك بنجاح'})).toHaveCount(0);expect(posts).toBe(2);
});
test('invalid PDF never leaves browser',async({page})=>{
 await page.route('**/api/v1/jobs/'+job.id,r=>r.fulfill({json:detail}));
 await page.route('**/api/v1/web/sessions/current',r=>r.fulfill({json:candidate}));
 let posts=0;
 await page.route('**/api/v1/web/candidate/cvs',r=>{if(r.request().method()==='POST')posts++;return r.fulfill({json:[]});});
 await page.goto('/jobs/'+job.id+'/apply');
 await page.getByLabel('رفع سيرة ذاتية PDF').setInputFiles({name:'fake.pdf',mimeType:'application/pdf',buffer:Buffer.from('not actually a PDF')});
 await page.getByRole('button',{name:'رفع PDF'}).click();
 await expect(page.getByText('تعذر إتمام العملية. تحقق من الجلسة وأعد المحاولة.')).toBeVisible();expect(posts).toBe(0);
});

test('quarantined CV can be rescanned through authenticated endpoint before selection',async({page})=>{
 await page.route('**/api/v1/jobs/'+job.id,r=>r.fulfill({json:detail}));
 await page.route('**/api/v1/web/sessions/current',r=>r.fulfill({json:candidate}));
 await page.route('**/api/v1/web/sessions/csrf',r=>r.fulfill({json:{requestToken:'synthetic'}}));
 let scanned=false;
 await page.route('**/api/v1/web/candidate/cvs',r=>r.fulfill({json:[{...cv,status:scanned?'Clean':'Quarantined'}]}));
 await page.route('**/api/v1/web/candidate/cvs/'+cvId+'/rescan',r=>{
  expect(r.request().method()).toBe('POST');expect(r.request().headers()['x-csrf-token']).toBe('synthetic');
  scanned=true;return r.fulfill({json:cv});
 });
 await page.goto('/jobs/'+job.id+'/apply');
 await expect(page.getByRole('combobox').locator('option').filter({hasText:cv.name})).toBeDisabled();
 await page.getByRole('button',{name:'إعادة فحص '+cv.name}).click();
 await expect(page.getByText('اجتازت السيرة الفحص')).toBeVisible();
 await expect(page.getByRole('combobox').locator('option').filter({hasText:cv.name})).toBeEnabled();
 await page.getByRole('combobox').selectOption(cvId);
 await expect(page.getByRole('checkbox')).not.toBeChecked();
 await expect(page.getByRole('button',{name:'إرسال الطلب'})).toBeDisabled();
});

const appId='aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa';
const applicationItem={id:appId,jobId:job.id,status:'Review',revision:1,createdAt:stamp,updatedAt:stamp,availability:'Available',jobTitle:job.title,companyName:'PRIVATE_ORG'};
test('my applications uses real statuses, redacts unavailable titles and preserves exact cursor',async({page})=>{
 await page.route('**/api/v1/web/sessions/current',r=>r.fulfill({json:candidate}));
 const requests:URL[]=[];
 await page.route('**/api/v1/web/candidate/applications?*',r=>{
  const url=new URL(r.request().url());requests.push(url);
  return r.fulfill({json:url.searchParams.has('beforeId')?{items:[{...applicationItem,id:'bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbbb',jobTitle:'PRIVATE_TITLE',availability:'Unavailable',status:'Interview'}],next:null}:{items:[applicationItem],next:{id:appId,createdAt:stamp}}});
 });
 await page.goto('/candidate/applications');
 await expect(page.getByRole('heading',{name:job.title})).toBeVisible();
 await expect(page.getByText('قيد المراجعة')).toBeVisible();
 const b=await page.locator('main article').first().boundingBox();expect(b).not.toBeNull();expect([b!.x,b!.y,b!.width,b!.height]).toEqual([300,220,840,110]);
 await page.getByRole('button',{name:'عرض المزيد'}).click();
 await expect(page.getByText('دعوة للمقابلة')).toBeVisible();
 await expect(page.getByText('إعلان غير متاح')).toBeVisible();
 await expect(page.getByText('PRIVATE_TITLE')).toHaveCount(0);await expect(page.getByText('PRIVATE_ORG')).toHaveCount(0);
 expect(requests[1].searchParams.get('beforeCreatedAt')).toBe(stamp);expect(requests[1].searchParams.get('beforeId')).toBe(appId);
});
test('saved jobs redact closed data, preserve cursor and remove with CSRF before refetch',async({page})=>{
 await page.route('**/api/v1/web/sessions/current',r=>r.fulfill({json:candidate}));
 await page.route('**/api/v1/web/sessions/csrf',r=>r.fulfill({json:{requestToken:'synthetic'}}));
 const item={jobId:job.id,savedAt:stamp,availability:'Available',job};
 const closed={jobId:second.id,savedAt:stamp,availability:'Unavailable',job:{...second,title:'PRIVATE_CLOSED_TITLE'}};
 let removed=false;const requests:URL[]=[];
 await page.route('**/api/v1/web/candidate/saved-jobs?*',r=>{const u=new URL(r.request().url());requests.push(u);return r.fulfill({json:removed?{items:[item],next:null}:u.searchParams.has('beforeJobId')?{items:[closed],next:null}:{items:[item],next:{jobId:job.id,savedAt:stamp}}});});
 await page.route('**/api/v1/web/candidate/saved-jobs/'+second.id,r=>{expect(r.request().method()).toBe('DELETE');expect(r.request().headers()['x-csrf-token']).toBe('synthetic');removed=true;return r.fulfill({status:204});});
 await page.goto('/candidate/saved-jobs');await expect(page.getByRole('heading',{name:job.title})).toBeVisible();
 const b=await page.locator('main article').first().boundingBox();expect(b).not.toBeNull();expect([b!.x,b!.y,b!.width,b!.height]).toEqual([64,230,428,148]);
 await page.getByRole('button',{name:'عرض المزيد'}).click();
 await expect(page.getByText('إعلان غير متاح',{exact:true})).toBeVisible();await expect(page.getByText('PRIVATE_CLOSED_TITLE')).toHaveCount(0);
 expect(requests[1].searchParams.get('beforeSavedAt')).toBe(stamp);expect(requests[1].searchParams.get('beforeJobId')).toBe(job.id);
 await page.getByRole('button',{name:'إزالة من المحفوظات: إعلان غير متاح'}).click();
 await expect(page.getByText('إعلان غير متاح',{exact:true})).toHaveCount(0);await expect(page.getByRole('heading',{name:job.title})).toBeVisible();expect(removed).toBe(true);
});
test('candidate collections block employer and discard response after session changes',async({page})=>{
 let changed=false,requests=0,employer=true;
 await page.route('**/api/v1/web/sessions/current',r=>r.fulfill({json:employer?{...candidate,accountKind:'Employer'}:changed?{...candidate,userId:'other',sessionId:'other-session'}:candidate}));
 await page.route('**/api/v1/web/candidate/applications?*',r=>{requests++;changed=true;return r.fulfill({json:{items:[applicationItem],next:null}});});
 await page.goto('/candidate/applications');await expect(page.getByText('هذه الصفحة للباحثين عن عمل فقط.')).toBeVisible();expect(requests).toBe(0);
 employer=false;await page.reload();
 await expect(page.getByText('تعذر تحميل الطلبات')).toBeVisible();await expect(page.getByRole('heading',{name:job.title})).toHaveCount(0);expect(requests).toBe(1);
});
test('candidate collections are responsive and distinguish empty from request failure',async({page})=>{
 await page.route('**/api/v1/web/sessions/current',r=>r.fulfill({json:candidate}));
 await page.route('**/api/v1/web/candidate/applications?*',r=>r.fulfill({json:{items:[applicationItem],next:null}}));
 await page.route('**/api/v1/web/candidate/saved-jobs?*',r=>r.fulfill({json:{items:[{jobId:job.id,savedAt:stamp,availability:'Available',job}],next:null}}));
 for(const route of ['/candidate/applications','/candidate/saved-jobs'])for(const width of [320,390,768,1440]){
  await page.setViewportSize({width,height:1024});await page.goto(route);
  await expect(page.getByRole('heading',{name:job.title})).toBeVisible();expect(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth)).toBe(true);
 }
 await page.unroute('**/api/v1/web/candidate/saved-jobs?*');await page.route('**/api/v1/web/candidate/saved-jobs?*',r=>r.fulfill({status:503,json:{}}));await page.reload();await expect(page.getByText('تعذر تحميل المحفوظات')).toBeVisible();
});

test('receipt confirmation opens real candidate applications route',async({page})=>{
 await page.route('**/api/v1/jobs/'+job.id,r=>r.fulfill({json:detail}));
 await page.route('**/api/v1/web/sessions/current',r=>r.fulfill({json:candidate}));
 await page.route('**/api/v1/web/candidate/cvs',r=>r.fulfill({json:[cv]}));
 await page.route('**/api/v1/web/sessions/csrf',r=>r.fulfill({json:{requestToken:'synthetic'}}));
 await page.route('**/api/v1/web/candidate/jobs/'+job.id+'/applications',r=>r.fulfill({status:201,json:receipt}));
 await page.route('**/api/v1/web/candidate/applications?*',r=>r.fulfill({json:{items:[{...applicationItem,status:'Submitted'}],next:null}}));
 await page.goto('/jobs/'+job.id+'/apply');
 await page.getByRole('combobox').selectOption(cvId);
 await page.getByRole('checkbox').check();
 await page.getByRole('button',{name:'إرسال الطلب'}).click();
 await page.getByRole('link',{name:'متابعة طلباتي'}).click();
 await expect(page).toHaveURL(/\/candidate\/applications$/);
 await expect(page.getByText('تم استلام الطلب')).toBeVisible();
});

const profile={displayName:'اسم تجريبي',version:3,headline:'مطوّر',city:'عدن',summary:'نبذة محفوظة',experience:[{employer:'Synthetic',title:'Developer',start:'2020-01-01',end:null,description:null}],education:[],skills:['C#'],preferences:{desiredTitle:'Developer',desiredCity:'عدن',employmentType:'FullTime',remote:true,workMode:'Remote'}};
test('profile preserves other aggregate fields and uses expected version and fresh CSRF',async({page})=>{
 await page.route('**/api/v1/web/sessions/current',r=>r.fulfill({json:candidate}));
 await page.route('**/api/v1/web/sessions/csrf',r=>r.fulfill({json:{requestToken:'synthetic'}}));
 await page.route('**/api/v1/web/candidate/cvs',r=>r.fulfill({json:[]}));
 let saved=false;
 await page.route('**/api/v1/web/candidate/profile',r=>{
  if(r.request().method()==='PUT'){const data=r.request().postDataJSON();expect(data.version).toBe(3);expect(data.summary).toBe(profile.summary);expect(data.experience).toEqual(profile.experience);expect(data.preferences).toEqual(profile.preferences);expect(data.skills).toEqual(['C#','SQL']);expect(data.headline).toBe('مهندس');expect(data.displayName).toBe('اسم جديد');expect(r.request().headers()['x-csrf-token']).toBe('synthetic');saved=true;return r.fulfill({json:{...profile,...data,version:4}});}
  return r.fulfill({json:profile});
 });
 await page.goto('/candidate/profile');
 await expect(page.getByRole('textbox',{name:'المسمى الوظيفي'})).toHaveValue('مطوّر');
 await expect(page.getByRole('textbox',{name:'الاسم الكامل'})).toHaveValue('اسم تجريبي');
 await page.getByRole('textbox',{name:'الاسم الكامل'}).fill('اسم جديد');
 await page.getByRole('textbox',{name:'المسمى الوظيفي'}).fill('مهندس');
 await page.getByRole('textbox',{name:'المهارات'}).fill('C#، SQL');
 await page.getByRole('button',{name:'حفظ التعديلات'}).click();
 await expect(page.getByText('النسخة المحفوظة: 4')).toBeVisible();expect(saved).toBe(true);
});
test('profile conflict does not overwrite later version; explicit reload',async({page})=>{
 await page.route('**/api/v1/web/sessions/current',r=>r.fulfill({json:candidate}));
 await page.route('**/api/v1/web/sessions/csrf',r=>r.fulfill({json:{requestToken:'synthetic'}}));
 await page.route('**/api/v1/web/candidate/cvs',r=>r.fulfill({json:[]}));
 let conflicting=false;
 await page.route('**/api/v1/web/candidate/profile',r=>{if(r.request().method()==='PUT'){conflicting=true;return r.fulfill({status:409,json:{}});}return r.fulfill({json:conflicting?{...profile,version:4,headline:'نسخة أخرى'}:profile});});
 await page.goto('/candidate/profile');await page.getByRole('textbox',{name:'المسمى الوظيفي'}).fill('تعديل');
 await page.getByRole('button',{name:'حفظ التعديلات'}).click();await expect(page.getByText('تم تعديل الملف في جلسة أخرى.',{exact:false})).toBeVisible();
 await expect(page.getByRole('textbox',{name:'المسمى الوظيفي'})).toHaveValue('تعديل');
 await expect(page.getByRole('button',{name:'حفظ التعديلات'})).toBeDisabled();
 await page.getByRole('button',{name:'إعادة تحميل الملف (تجاهل التعديلات المحلية)'}).click();
 await expect(page.getByRole('textbox',{name:'المسمى الوظيفي'})).toHaveValue('نسخة أخرى');
});
test('login checks session receipt and uses CSRF without local token storage',async({page})=>{
 await page.route('**/api/v1/web/sessions/csrf',r=>r.fulfill({json:{requestToken:'synthetic'}}));
 await page.route('**/api/v1/web/sessions/current',r=>r.fulfill({json:candidate}));
 await page.route('**/api/v1/web/candidate/profile',r=>r.fulfill({json:profile}));
 await page.route('**/api/v1/web/candidate/cvs',r=>r.fulfill({json:[]}));
 let posts=0;
 await page.route('**/api/v1/web/sessions/login',r=>{posts++;expect(r.request().headers()['x-csrf-token']).toBe('synthetic');expect(r.request().postDataJSON()).toEqual({email:'synthetic@example.invalid',password:' synthetic password '});return r.fulfill({json:candidate});});
 await page.goto('/login');await page.getByRole('textbox',{name:'البريد الإلكتروني'}).fill('synthetic@example.invalid');await page.getByLabel('كلمة المرور',{exact:true}).fill(' synthetic password ');
 await page.getByRole('button',{name:'تسجيل الدخول'}).click();
 await expect(page).toHaveURL(/\/candidate\/profile$/);await expect(page.getByRole('heading',{name:'ملفك الشخصي'})).toBeVisible();expect(posts).toBe(1);
 expect(await page.evaluate(()=>[localStorage.length,sessionStorage.length])).toEqual([0,0]);
});
test('failed login is generic and no navigation on mismatched session',async({page})=>{
 await page.route('**/api/v1/web/sessions/csrf',r=>r.fulfill({json:{requestToken:'synthetic'}}));
 await page.route('**/api/v1/web/sessions/current',r=>r.fulfill({json:{...candidate,userId:'other'}}));
 let posts=0;
 await page.route('**/api/v1/web/sessions/login',r=>++posts===1?r.fulfill({status:401,json:{}}):r.fulfill({json:candidate}));
 await page.goto('/login');await page.getByRole('textbox',{name:'البريد الإلكتروني'}).fill('synthetic@example.invalid');
 await page.getByLabel('كلمة المرور',{exact:true}).fill('synthetic password');await page.getByRole('button',{name:'تسجيل الدخول'}).click();
 await expect(page.getByText('بيانات الدخول غير صحيحة أو الحساب غير مؤكد.')).toBeVisible();
 await page.getByLabel('كلمة المرور',{exact:true}).fill('synthetic password');await page.getByRole('button',{name:'تسجيل الدخول'}).click();
 await expect(page.getByText('تعذر إتمام العملية، حاول مجدداً.')).toBeVisible();await expect(page).toHaveURL(/\/login$/);
});
test('registration uniform acknowledgement and mailbox owner final password confirmation',async({page})=>{
 let registered=false,confirmed=false;
 await page.route('**/api/v1/accounts/register',r=>{expect(r.request().postDataJSON()).toEqual({displayName:'باحث اصطناعي',email:'synthetic@example.invalid',password:'provisional password',accountKind:'Candidate',phoneNumber:'+12025550100'});registered=true;return r.fulfill({status:202,json:{message:'Acknowledged'}});});
 await page.route('**/api/v1/accounts/confirm-email',r=>{expect(r.request().postDataJSON()).toEqual({token:'synthetic-token',password:'final password chosen'});confirmed=true;return r.fulfill({status:204});});
 await page.goto('/register');await page.getByRole('textbox',{name:'الاسم الكامل'}).fill('باحث اصطناعي');await page.getByRole('textbox',{name:'البريد الإلكتروني'}).fill('synthetic@example.invalid');await page.getByRole('textbox',{name:'رقم الهاتف'}).fill('+12025550100');await page.getByLabel('كلمة المرور',{exact:true}).fill('provisional password');await page.getByRole('button',{name:'إنشاء حساب'}).click();
 await expect(page.getByText('إذا كان البريد مؤهلاً', {exact:false})).toBeVisible();expect(registered).toBe(true);
 await page.getByRole('link',{name:'تأكيد الحساب'}).click();await page.getByLabel('رمز التحقق المرسل إلى البريد').fill('synthetic-token');await page.getByLabel('كلمة المرور النهائية').fill('final password chosen');await page.getByRole('button',{name:'تأكيد الحساب'}).click();await expect(page.getByText('تم تأكيد الحساب.',{exact:false})).toBeVisible();expect(confirmed).toBe(true);
});
test('profile, login and signup fit original viewport and responsive widths',async({page})=>{
 await page.route('**/api/v1/web/sessions/current',r=>r.fulfill({json:candidate}));
 await page.route('**/api/v1/web/candidate/profile',r=>r.fulfill({json:{...profile,version:0,headline:null,city:null,skills:[]}}));
 await page.route('**/api/v1/web/candidate/cvs',r=>r.fulfill({json:[]}));
 for(const [route,node,button,y] of [['/candidate/profile','1:274','حفظ التعديلات',706],['/login','1:301','تسجيل الدخول',460],['/register','1:322','إنشاء حساب',624]] as const){
 await page.goto(route);await expect(page.getByRole('button',{name:button})).toBeVisible();
 const p=await page.locator('[data-figma-node="'+node+'"]').boundingBox(),b=await page.getByRole('button',{name:button}).boundingBox();
 expect([p!.x,p!.y,p!.width,p!.height]).toEqual([370,126,700,760]);expect([b!.x,b!.y,b!.width,b!.height]).toEqual([410,y,620,48]);
 for(const width of [320,390,768,1440]){await page.setViewportSize({width,height:1024});expect(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth)).toBe(true);}
 }
});

test('profile uploads owned PDF and shows service scan status separately from save',async({page})=>{
 await page.route('**/api/v1/web/sessions/current',r=>r.fulfill({json:candidate}));
 await page.route('**/api/v1/web/sessions/csrf',r=>r.fulfill({json:{requestToken:'synthetic'}}));
 await page.route('**/api/v1/web/candidate/profile',r=>r.fulfill({json:profile}));
 let uploaded=false;
 await page.route('**/api/v1/web/candidate/cvs',r=>{
  if(r.request().method()==='POST'){expect(r.request().headers()['x-file-name']).toBe(encodeURIComponent('سيرة.pdf'));expect(r.request().headers()['x-csrf-token']).toBe('synthetic');expect(r.request().postData()).toBe('%PDF-1.4 synthetic');uploaded=true;return r.fulfill({status:201,json:{...cv,name:'سيرة.pdf',status:'Quarantined'}});}
  return r.fulfill({json:uploaded?[{...cv,name:'سيرة.pdf',status:'Quarantined'}]:[]});
 });
 await page.goto('/candidate/profile');
 await page.getByLabel('السيرة الذاتية',{exact:true}).setInputFiles({name:'سيرة.pdf',mimeType:'application/pdf',buffer:Buffer.from('%PDF-1.4 synthetic')});
 await page.getByRole('button',{name:'رفع PDF'}).click();
 await expect(page.getByText('تم رفع السيرة وهي قيد الفحص')).toBeVisible();await expect(page.getByText('سيرة.pdf — قيد الفحص')).toBeVisible();expect(uploaded).toBe(true);
 await expect(page.getByLabel('السيرة الذاتية',{exact:true})).toHaveValue('');
});
test('profile rejects employer and discards data after a session switch',async({page})=>{
 let employer=true,changed=false,reads=0;
 await page.route('**/api/v1/web/sessions/current',r=>r.fulfill({json:employer?{...candidate,accountKind:'Employer'}:changed?{...candidate,userId:'other',sessionId:'other-session'}:candidate}));
 await page.route('**/api/v1/web/candidate/profile',r=>{reads++;changed=true;return r.fulfill({json:profile});});
 await page.goto('/candidate/profile');await expect(page.getByText('الملف الشخصي متاح للباحثين عن عمل فقط.',{exact:false})).toBeVisible();expect(reads).toBe(0);
 employer=false;await page.reload();await expect(page.getByText('تعذر تحميل الملف الشخصي')).toBeVisible();await expect(page.getByRole('textbox',{name:'المسمى الوظيفي'})).toHaveCount(0);expect(reads).toBe(1);
});

test('employer registration selects only public employer kind',async({page})=>{
 let posted=false;
 await page.route('**/api/v1/accounts/register',r=>{
  expect(r.request().postDataJSON().accountKind).toBe('Employer');
  posted=true;return r.fulfill({status:202,json:{message:'Acknowledged'}});
 });
 await page.goto('/register');
 await page.getByLabel('الاسم الكامل').fill('جهة اختبار');
 await page.getByLabel('البريد الإلكتروني').fill('synthetic@example.invalid');
 await page.getByRole('combobox',{name:'نوع الحساب'}).selectOption('Employer');
 await page.getByLabel('كلمة المرور',{exact:true}).fill('provisional password');
 await page.getByRole('button',{name:'إنشاء حساب'}).click();
 await expect(page.getByText('إذا كان البريد مؤهلاً',{exact:false})).toBeVisible();
 expect(posted).toBe(true);
});

test('session management ends only other owned sessions and retains current session',async({page})=>{
 const otherA={...candidate,sessionId:'88888888-8888-4888-8888-888888888888'},otherB={...candidate,sessionId:'99999999-9999-4999-8999-999999999999'};
 let sessions=[candidate,otherA,otherB];const ended:string[]=[];
 await page.route('**/api/v1/web/sessions/current',r=>r.fulfill({json:candidate}));
 await page.route('**/api/v1/web/sessions/csrf',r=>r.fulfill({json:{requestToken:'synthetic'}}));
 await page.route('**/api/v1/web/sessions/',r=>r.fulfill({json:sessions}));
 for(const item of [otherA,otherB])await page.route('**/api/v1/web/sessions/'+item.sessionId,r=>{
  expect(r.request().method()).toBe('DELETE');expect(r.request().headers()['x-csrf-token']).toBe('synthetic');
  ended.push(item.sessionId);sessions=sessions.filter(s=>s.sessionId!==item.sessionId);return r.fulfill({status:204});
 });
 await page.goto('/account/security');
 await expect(page.getByRole('heading',{name:'الجلسة الحالية'})).toBeVisible();
 await expect(page.getByRole('heading',{name:'جلسة أخرى',exact:true})).toHaveCount(2);
 await page.getByRole('button',{name:'إنهاء الجلسات الأخرى'}).click();
 await expect(page.getByRole('heading',{name:'جلسة أخرى',exact:true})).toHaveCount(0);
 await expect(page.getByRole('heading',{name:'الجلسة الحالية'})).toBeVisible();
 expect(ended).toEqual([otherA.sessionId,otherB.sessionId]);
 await expect(page.getByRole('button',{name:'إنهاء الجلسات الأخرى'})).toBeDisabled();
 for(const width of [320,390,768,1440]){await page.setViewportSize({width,height:1024});expect(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth)).toBe(true);}
});
test('sessions reject mismatched account response without exposing other sessions',async({page})=>{
 await page.route('**/api/v1/web/sessions/current',r=>r.fulfill({json:candidate}));
 await page.route('**/api/v1/web/sessions/',r=>r.fulfill({json:[{...candidate,userId:'different'}]}));
 await page.goto('/account/security');await expect(page.getByText('تعذر تحميل الجلسات')).toBeVisible();
 await expect(page.getByRole('heading',{name:'الجلسة الحالية'})).toHaveCount(0);
});
test('current-session logout clears UI and navigates only after successful API response',async({page})=>{
 await page.route('**/api/v1/web/sessions/current',r=>r.fulfill({json:candidate}));
 await page.route('**/api/v1/web/sessions/csrf',r=>r.fulfill({json:{requestToken:'synthetic'}}));
 await page.route('**/api/v1/web/sessions/',r=>r.fulfill({json:[candidate]}));
 let logout=false;
 await page.route('**/api/v1/web/sessions/logout',r=>{expect(r.request().method()).toBe('POST');expect(r.request().headers()['x-csrf-token']).toBe('synthetic');logout=true;return r.fulfill({status:204});});
 await page.goto('/account/security');await expect(page.getByRole('heading',{name:'الجلسة الحالية'})).toBeVisible();
 await page.getByRole('button',{name:'تسجيل الخروج'}).click();await expect(page).toHaveURL(/\/login$/);expect(logout).toBe(true);
});

const employerRequest={id:'12345678-1234-4234-8234-123456789abc',organizationId:'12345678-1234-4234-8234-123456789abd',title:'احتياج مطور برمجيات',headcount:2,city:'صنعاء',employmentType:'FullTime',requirements:'خبرة تطوير',status:'NeedsInformation',revision:2,createdAt:stamp,updatedAt:stamp,clarificationMessage:'يرجى توضيح المؤهلات',workMode:'Hybrid'};
const employerRoot='/employer/staffing-requests';
const employerApi='**/api/v1/web/employer/staffing-requests';
test('WEB-11 employer list, search, detail and responsive containment',async({page})=>{
 await page.route('**/api/v1/web/sessions/current',r=>r.fulfill({json:{...candidate,accountKind:'Employer'}}));
 await page.route(employerApi,r=>{expect(r.request().method()).toBe('GET');return r.fulfill({json:[employerRequest]});});
 await page.route(employerApi+'/'+employerRequest.id,r=>r.fulfill({json:employerRequest}));
 await page.goto(employerRoot);
 await expect(page.getByRole('link',{name:/احتياج مطور برمجيات/})).toBeVisible();
 await page.getByRole('textbox',{name:'ابحث في طلباتي'}).fill('غير موجود');
 await expect(page.getByText('لا توجد نتائج في الطلبات المحملة.')).toBeVisible();
 await page.getByRole('textbox',{name:'ابحث في طلباتي'}).clear();
 await page.getByRole('link',{name:/احتياج مطور برمجيات/}).click();
 await expect(page.getByText('يرجى توضيح المؤهلات')).toBeVisible();
 await page.getByText('المتطلبات',{exact:true}).click();
 await expect(page.getByText('خبرة تطوير')).toBeVisible();
 await expect(page.getByText('مطلوب استكمال',{exact:true})).toBeVisible();
 await expect(page.getByRole('button',{name:/نشر|مرشحين/})).toHaveCount(0);
 for(const width of [320,390,768,1440]){
  await page.setViewportSize({width,height:1024});expect(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth)).toBe(true);
 }
 await page.getByRole('link',{name:'العودة إلى طلباتي'}).click();
 await expect(page.getByRole('link',{name:/احتياج مطور برمجيات/})).toBeVisible();
});
test('WEB-11 rejects candidate view and conceals forbidden or missing details',async({page})=>{
 let kind='Candidate',requests=0;
 await page.route('**/api/v1/web/sessions/current',r=>r.fulfill({json:{...candidate,accountKind:kind}}));
 await page.route(employerApi,r=>{requests++;return r.fulfill({json:[]});});
 await page.goto(employerRoot);
 await expect(page.getByRole('main').getByRole('alert')).toContainText('هذه الصفحة لأصحاب العمل فقط');
 expect(requests).toBe(0);
 kind='Employer';
 await page.route(employerApi+'/'+employerRequest.id,r=>r.fulfill({status:403,json:{detail:'SHOULD_NOT_RENDER'}}));
 await page.goto(employerRoot+'/'+employerRequest.id);
 await expect(page.getByRole('main').getByRole('alert')).toContainText('الطلب غير متاح');
 await expect(page.getByText('SHOULD_NOT_RENDER')).toHaveCount(0);
 await page.goto(employerRoot);
 await expect(page.getByText('لا توجد طلبات احتياج بعد.')).toBeVisible();
});
test('WEB-11 paginates with last UUID and retries an unavailable list',async({page})=>{
 const batch=Array.from({length:50},(_,i)=>({...employerRequest,id:'12345678-1234-4234-8234-'+String(i+1).padStart(12,'0'),title:'احتياج '+(i+1)}));
 let count=0;
 await page.route('**/api/v1/web/sessions/current',r=>r.fulfill({json:{...candidate,accountKind:'Employer'}}));
 await page.route(employerApi+'*',r=>{
  const u=new URL(r.request().url());count++;
  if(count===1)return r.fulfill({status:503,json:{}});
  if(u.searchParams.has('after')){expect(u.searchParams.get('after')).toBe(batch[49].id);return r.fulfill({json:[employerRequest]});}
  return r.fulfill({json:batch});
 });
 await page.goto(employerRoot);
 await expect(page.getByRole('main').getByRole('alert')).toContainText('تعذر تحميل الطلبات');
 await page.getByRole('button',{name:'إعادة المحاولة'}).click();
 await expect(page.getByText('عرض 50 من 50 سجل محمّل')).toBeVisible();
 await page.getByRole('button',{name:'عرض المزيد'}).click();
 await expect(page.getByText('عرض 51 من 51 سجل محمّل')).toBeVisible();
 await expect(page.getByRole('button',{name:'عرض المزيد'})).toHaveCount(0);
});

const org={id:employerRequest.organizationId,name:'جهة عمل اختبارية',status:'Verified',version:1,createdAt:stamp};
const orgApi='**/api/v1/web/employer/organizations';
async function fillStaffing(page:import('@playwright/test').Page){
 await page.getByLabel('المسمى المطلوب',{exact:true}).fill('مطوّر برمجيات');
 await page.getByLabel('العدد المطلوب',{exact:true}).fill('2');
 await page.getByLabel('نوع الدوام',{exact:true}).selectOption('FullTime');
 await page.getByLabel('نمط العمل',{exact:true}).selectOption('Remote');
 await page.getByLabel('المتطلبات والملاحظات',{exact:true}).fill('متطلبات اختبار');
}
test('WEB-12 creates only an employer request and retries ambiguous response with identical key and body',async({page})=>{
 await page.route('**/api/v1/web/sessions/current',r=>r.fulfill({json:{...candidate,accountKind:'Employer'}}));
 await page.route('**/api/v1/web/sessions/csrf',r=>r.fulfill({json:{requestToken:'synthetic-csrf'}}));
 await page.route(orgApi,r=>r.fulfill({json:[org,{...org,id:'12345678-1234-4234-8234-123456789abe',name:'جهة موقوفة',status:'Suspended'}]}));
 const requests:{key:string;body:unknown}[]=[];
 await page.route(employerApi,r=>{
  expect(r.request().method()).toBe('POST');
  expect(r.request().headers()['x-csrf-token']).toBe('synthetic-csrf');
  requests.push({key:r.request().headers()['idempotency-key'],body:r.request().postDataJSON()});
  if(requests.length===1)return r.fulfill({status:503,json:{}});
  return r.fulfill({status:200,json:{...employerRequest,status:'Submitted',revision:0}});
 });
 await page.goto(employerRoot+'/new');
 await expect(page.getByLabel('اسم جهة العمل').locator('option')).toHaveCount(2);
 await fillStaffing(page);
 await page.getByRole('button',{name:'إرسال طلب الاحتياج'}).click();
 await expect(page.getByRole('main').getByRole('alert')).toContainText('تعذر تأكيد الاستلام');
 await expect(page.getByLabel('المسمى المطلوب')).toBeDisabled();
 await expect(page.getByRole('heading',{name:'تم استلام طلب الاحتياج'})).toHaveCount(0);
 await page.getByRole('button',{name:'إعادة محاولة الطلب نفسه'}).click();
 await expect(page.getByRole('heading',{name:'تم استلام طلب الاحتياج'})).toBeVisible();
 expect(requests).toHaveLength(2);expect(requests[0]).toEqual(requests[1]);
 expect(requests[0].body).toEqual({organizationId:org.id,details:{title:'مطوّر برمجيات',headcount:2,city:'',employmentType:'FullTime',workMode:'Remote',requirements:'متطلبات اختبار'}});
 await expect(page.getByText('لن يُنشر إعلان تلقائيًا.',{exact:false})).toBeVisible();
});
test('WEB-12 clarification preserves contract details; cancellation uses revision and no details',async({page})=>{
 await page.route('**/api/v1/web/sessions/current',r=>r.fulfill({json:{...candidate,accountKind:'Employer'}}));
 await page.route('**/api/v1/web/sessions/csrf',r=>r.fulfill({json:{requestToken:'synthetic-csrf'}}));
 let snapshot={...employerRequest};const bodies:unknown[]=[];
 await page.route(employerApi+'/'+snapshot.id,r=>r.fulfill({json:snapshot}));
 await page.route(employerApi+'/'+snapshot.id+'/actions',r=>{
  const body=r.request().postDataJSON();bodies.push(body);expect(body.revision).toBe(snapshot.revision);
  snapshot={...snapshot,revision:snapshot.revision+1,status:body.command==='Clarify'?'Submitted':'CancellationRequested'};
  return r.fulfill({json:snapshot});
 });
 await page.goto(employerRoot+'/'+snapshot.id+'/clarify');
 await expect(page.getByLabel('ملاحظات الإدارة')).toHaveValue(employerRequest.clarificationMessage);
 await expect(page.getByLabel('مرفق اختياري')).toBeDisabled();
 await page.getByLabel('التوضيح المطلوب').fill('الخبرة المطلوبة سنتان');
 await page.getByRole('button',{name:'إرسال الاستكمال'}).click();
 await expect(page.getByRole('heading',{name:'تم إرسال الاستكمال',exact:true})).toBeVisible();
 expect(bodies[0]).toEqual({revision:2,command:'Clarify',reason:'الخبرة المطلوبة سنتان',details:{title:employerRequest.title,headcount:2,city:'صنعاء',employmentType:'FullTime',requirements:'خبرة تطوير',workMode:'Hybrid'}});
 await page.goto(employerRoot+'/'+snapshot.id+'/cancel');
 await page.getByLabel('سبب طلب الإلغاء').fill('تغير الاحتياج');
 await page.getByLabel('ملاحظات إضافية (اختياري)').fill('تجريبي');
 await page.getByRole('button',{name:'إرسال طلب الإلغاء'}).click();
 await expect(page.getByRole('heading',{name:'تم إرسال طلب الإلغاء',exact:true})).toBeVisible();
 expect(bodies[1]).toEqual({revision:3,command:'RequestCancellation',reason:'تغير الاحتياج\nتجريبي'});
 await expect(page.getByText('لم يتم إلغاء الاحتياج تلقائيًا.',{exact:false})).toBeVisible();
 await page.goto(employerRoot+'/'+snapshot.id+'/cancel');
 await expect(page.getByRole('main').getByRole('alert')).toContainText('لا يمكن تنفيذ هذا الإجراء');
});
test('WEB-12 stale revision requires explicit reload and no success',async({page})=>{
 await page.route('**/api/v1/web/sessions/current',r=>r.fulfill({json:{...candidate,accountKind:'Employer'}}));
 await page.route('**/api/v1/web/sessions/csrf',r=>r.fulfill({json:{requestToken:'synthetic-csrf'}}));
 let snapshot={...employerRequest};let writes=0;
 await page.route(employerApi+'/'+snapshot.id,r=>r.fulfill({json:snapshot}));
 await page.route(employerApi+'/'+snapshot.id+'/actions',r=>{writes++;snapshot={...snapshot,status:'Cancelled',revision:3};return r.fulfill({status:409,json:{}});});
 await page.goto(employerRoot+'/'+snapshot.id+'/cancel');
 await page.getByLabel('سبب طلب الإلغاء').fill('تجريبي');
 await page.getByRole('button',{name:'إرسال طلب الإلغاء'}).click();
 await expect(page.getByRole('button',{name:'إرسال طلب الإلغاء'})).toBeDisabled();
 await page.getByRole('button',{name:'تحديث حالة الطلب'}).click();
 await expect(page.getByRole('main').getByRole('alert')).toContainText('لا يمكن تنفيذ هذا الإجراء');
 expect(writes).toBe(1);
});
test('WEB-12 candidate blocked, suspended-only organization blocked, mobile containment',async({page})=>{
 let kind='Candidate',eligible=false,reads=0;
 await page.route('**/api/v1/web/sessions/current',r=>r.fulfill({json:{...candidate,accountKind:kind}}));
 await page.route(orgApi,r=>{reads++;return r.fulfill({json:[{...org,status:eligible?'Verified':'Suspended'}]});});
 await page.goto(employerRoot+'/new');
 await expect(page.getByRole('main').getByRole('alert')).toContainText('هذه الصفحة لأصحاب العمل فقط');expect(reads).toBe(0);
 kind='Employer';await page.reload();
 await expect(page.getByText('لا توجد جهة عمل مؤهلة',{exact:false})).toBeVisible();
 eligible=true;await page.reload();await expect(page.getByLabel('المسمى المطلوب')).toBeVisible();
 for(const width of [320,390,768,1440]){await page.setViewportSize({width,height:1024});expect(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth)).toBe(true);}
});
test('WEB-12 validates headcount bounds and rejects session change before POST',async({page})=>{
 let changed=false,writes=0;
 await page.route('**/api/v1/web/sessions/current',r=>r.fulfill({json:{...candidate,accountKind:'Employer',...(changed?{sessionId:'other-session',userId:'other-user'}:{})}}));
 await page.route(orgApi,r=>r.fulfill({json:[org]}));
 await page.route('**/api/v1/web/sessions/csrf',r=>{changed=true;return r.fulfill({json:{requestToken:'synthetic-csrf'}});});
 await page.route(employerApi,r=>{writes++;return r.fulfill({status:201,json:{...employerRequest,status:'Submitted'}});});
 await page.goto(employerRoot+'/new');await fillStaffing(page);
 await page.getByLabel('العدد المطلوب',{exact:true}).fill('1001');
 await page.getByRole('button',{name:'إرسال طلب الاحتياج'}).click();
 expect(await page.getByLabel('العدد المطلوب',{exact:true}).evaluate((e:HTMLInputElement)=>e.validity.rangeOverflow)).toBe(true);expect(writes).toBe(0);
 await page.getByLabel('العدد المطلوب',{exact:true}).fill('2');
 await page.getByRole('button',{name:'إرسال طلب الاحتياج'}).click();
 await expect(page.getByRole('main').getByRole('alert')).toContainText('تعذر تأكيد الاستلام');expect(writes).toBe(0);
 await expect(page.getByRole('heading',{name:'تم استلام طلب الاحتياج'})).toHaveCount(0);
});
test('WEB-12 malformed receipt never confirms a different organization',async({page})=>{
 await page.route('**/api/v1/web/sessions/current',r=>r.fulfill({json:{...candidate,accountKind:'Employer'}}));
 await page.route(orgApi,r=>r.fulfill({json:[org]}));
 await page.route('**/api/v1/web/sessions/csrf',r=>r.fulfill({json:{requestToken:'synthetic-csrf'}}));
 await page.route(employerApi,r=>r.fulfill({status:201,json:{...employerRequest,organizationId:'12345678-1234-4234-8234-123456789abe',status:'Submitted'}}));
 await page.goto(employerRoot+'/new');await fillStaffing(page);
 await page.getByRole('button',{name:'إرسال طلب الاحتياج'}).click();
 await expect(page.getByRole('main').getByRole('alert')).toContainText('تعذر تأكيد الاستلام');
 await expect(page.getByRole('heading',{name:'تم استلام طلب الاحتياج'})).toHaveCount(0);
});

const messagesUrl=employerApi+'/'+employerRequest.id+'/messages';
const staffMessage={id:'12345678-1234-4234-8234-123456789a01',requestId:employerRequest.id,senderRole:'Staff',body:'يرجى توضيح الخبرة',createdAt:stamp};
const orgContact={...org,contactPhone:'+967700000000',contactEmail:'test@example.invalid',city:'صنعاء',website:null};
test('WEB-13 scoped messages use replay-safe UUID, real receipt and no candidate endpoint',async({page})=>{
 await page.route('**/api/v1/web/sessions/current',r=>r.fulfill({json:{...candidate,accountKind:'Employer'}}));
 await page.route('**/api/v1/web/sessions/csrf',r=>r.fulfill({json:{requestToken:'synthetic-csrf'}}));
 await page.route(employerApi,r=>r.fulfill({json:[employerRequest]}));
 await page.route(employerApi+'/'+employerRequest.id,r=>r.fulfill({json:employerRequest}));
 const requests:unknown[]=[];let sent:typeof staffMessage|undefined;
 await page.route(messagesUrl+'*',r=>{
  if(r.request().method()==='GET')return r.fulfill({json:{items:sent?[sent,staffMessage]:[staffMessage],next:null}});
  expect(r.request().headers()['x-csrf-token']).toBe('synthetic-csrf');const input=r.request().postDataJSON();requests.push(input);
  if(requests.length===1)return r.fulfill({status:503,json:{}});
  sent={...staffMessage,id:input.id,body:input.body,senderRole:'Employer'};return r.fulfill({status:201,json:sent});
 });
 await page.goto('/employer/messages');await page.getByRole('link',{name:employerRequest.title}).click();
 await expect(page.getByText(staffMessage.body,{exact:true})).toBeVisible();
 await page.getByLabel('رسالة جديدة').fill('رسالة اختبار');
 await page.getByRole('button',{name:'إرسال رسالة'}).click();
 await expect(page.getByText('تعذر تأكيد الإرسال',{exact:false})).toBeVisible();
 await expect(page.getByLabel('رسالة جديدة')).toBeDisabled();
 await page.getByRole('button',{name:'إعادة محاولة الرسالة نفسها'}).click();
 await expect(page.getByText('تم إرسال الرسالة.',{exact:true})).toBeVisible();
 expect(requests).toHaveLength(2);expect(requests[0]).toEqual(requests[1]);
 await expect(page.getByText('رسالة اختبار',{exact:true})).toBeVisible();
});
test('WEB-13 denies cross-request message and candidate routes',async({page})=>{
 let kind='Candidate',reads=0;
 await page.route('**/api/v1/web/sessions/current',r=>r.fulfill({json:{...candidate,accountKind:kind}}));
 await page.route(employerApi+'/'+employerRequest.id,r=>r.fulfill({json:employerRequest}));
 await page.route(messagesUrl+'*',r=>{reads++;return r.fulfill({json:{items:[{...staffMessage,requestId:org.id,body:'CROSS_REQUEST_DATA'}],next:null}});});
 await page.goto(employerRoot+'/'+employerRequest.id+'/messages');
 await expect(page.getByRole('main').getByRole('alert')).toContainText('هذه الصفحة لأصحاب العمل فقط');expect(reads).toBe(0);
 kind='Employer';await page.reload();
 await expect(page.getByRole('main').getByRole('alert')).toContainText('تعذر تحميل المراسلات');
 await expect(page.getByText('CROSS_REQUEST_DATA')).toHaveCount(0);
});
test('WEB-13 updates contact with version and creates organization without password',async({page})=>{
 await page.route('**/api/v1/web/sessions/current',r=>r.fulfill({json:{...candidate,accountKind:'Employer'}}));
 await page.route('**/api/v1/web/sessions/csrf',r=>r.fulfill({json:{requestToken:'synthetic-csrf'}}));
 let current={...orgContact};let creates=0;
 await page.route(orgApi,r=>{
  if(r.request().method()==='GET')return r.fulfill({json:[current]});
  creates++;const input=r.request().postDataJSON();expect(input).toEqual({name:'جهة جديدة',contactPhone:'+967700000001',contactEmail:'new@example.invalid',city:'عدن',website:null});
  return r.fulfill({status:201,json:{...current,...input,id:'12345678-1234-4234-8234-123456789a02',version:1,status:'Pending'}});
 });
 await page.route(orgApi+'/'+org.id,r=>{const input=r.request().postDataJSON();expect(input.version).toBe(1);expect(input.city).toBe('عدن');expect(r.request().headers()['x-csrf-token']).toBe('synthetic-csrf');current={...current,...input,version:2,status:'Pending'};return r.fulfill({json:current});});
 await page.goto('/employer/organizations');
 await page.getByLabel('المدينة',{exact:true}).fill('عدن');await page.getByRole('button',{name:'حفظ بيانات التواصل'}).click();
 await expect(page.getByText('تم حفظ بيانات التواصل.',{exact:false})).toBeVisible();
 await page.getByRole('link',{name:'تسجيل جهة عمل جديدة'}).click();await expect(page).toHaveURL(/organizations\/new$/);
 await page.getByLabel('اسم جهة العمل',{exact:true}).fill('جهة جديدة');await page.getByLabel('رقم الهاتف',{exact:true}).fill('+967700000001');
 await page.getByLabel('البريد المهني',{exact:true}).fill('new@example.invalid');await page.getByLabel('المدينة',{exact:true}).fill('عدن');
 await page.getByRole('button',{name:'تسجيل جهة عمل',exact:true}).click();
 await expect(page.getByText('تم تسجيل جهة العمل وهي قيد المراجعة.',{exact:false})).toBeVisible();expect(creates).toBe(1);
});
test('WEB-13 organization conflict blocks further writes and suspended organization is read-only',async({page})=>{
 await page.route('**/api/v1/web/sessions/current',r=>r.fulfill({json:{...candidate,accountKind:'Employer'}}));
 await page.route('**/api/v1/web/sessions/csrf',r=>r.fulfill({json:{requestToken:'synthetic-csrf'}}));
 let current={...orgContact};let writes=0;
 await page.route(orgApi,r=>r.fulfill({json:[current]}));
 await page.route(orgApi+'/'+org.id,r=>{writes++;current={...current,status:'Suspended',version:2};return r.fulfill({status:409,json:{}});});
 await page.goto('/employer/organizations');
 await page.getByRole('button',{name:'حفظ بيانات التواصل'}).click();
 await expect(page.getByRole('button',{name:'حفظ بيانات التواصل'})).toBeDisabled();
 await page.getByRole('button',{name:'تحديث البيانات'}).click();
 await expect(page.getByText('جهة العمل موقوفة؛ التعديل غير متاح.')).toBeVisible();expect(writes).toBe(1);
});
test('WEB-13 filters employer notifications and preserves precise composite cursor',async({page})=>{
 await page.route('**/api/v1/web/sessions/current',r=>r.fulfill({json:{...candidate,accountKind:'Employer'}}));
 await page.route('**/api/v1/web/sessions/csrf',r=>r.fulfill({json:{requestToken:'synthetic-csrf'}}));
 const one={id:'12345678-1234-4234-8234-123456789a03',type:'Staffing.Message',body:'رد من الإدارة',applicationId:null,createdAt:'2026-12-08T00:00:00.123456Z',readAt:null};
 let marked=false;
 await page.route('**/api/v1/web/notifications?*',r=>{
  const u=new URL(r.request().url());if(u.searchParams.has('before')){expect(u.searchParams.get('before')).toBe(one.createdAt);expect(u.searchParams.get('beforeId')).toBe(one.id);return r.fulfill({json:{items:[{...one,id:'12345678-1234-4234-8234-123456789a04',body:'إشعار أقدم'}],next:null,unreadCount:1}});}
  return r.fulfill({json:{items:[{...one,id:'12345678-1234-4234-8234-123456789a05',type:'Application.Submitted',applicationId:employerRequest.id,body:'CANDIDATE_DATA'},{...one,readAt:marked?stamp:null}],next:{createdAt:one.createdAt,id:one.id},unreadCount:1}});
 });
 await page.route('**/api/v1/web/notifications/'+one.id+'/read',r=>{expect(r.request().method()).toBe('PUT');expect(r.request().postDataJSON()).toEqual({read:true});marked=true;return r.fulfill({status:204});});
 await page.goto('/employer/notifications');await expect(page.getByRole('button',{name:/رد من الإدارة/})).toBeVisible();await expect(page.getByText('CANDIDATE_DATA')).toHaveCount(0);
 await page.getByRole('button',{name:/رد من الإدارة/}).click();await page.getByRole('button',{name:'عرض الإشعار'}).click();await expect(page.getByRole('button',{name:/رد من الإدارة.*مقروء/})).toBeVisible();
 await page.getByRole('button',{name:'عرض المزيد'}).click();await expect(page.getByRole('button',{name:/إشعار أقدم/})).toBeVisible();
 for(const width of [320,390,768,1440]){await page.setViewportSize({width,height:1024});expect(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth)).toBe(true);}
});

const web16App={id:'12345678-1234-4234-8234-123456789b01',jobId:job.id,status:'Interview',revision:2,createdAt:stamp,updatedAt:stamp};
const web16Path='/candidate/applications/'+web16App.id;
const web16Api='**/api/v1/web/candidate/applications/'+web16App.id;
const web16Interview={id:'12345678-1234-4234-8234-123456789b02',applicationId:web16App.id,status:'Invited',revision:0,startsAt:'2099-12-16T07:00:00Z',durationMinutes:30,timeZone:'Asia/Aden',mode:'Remote',instructions:'تعليمات من الإدارة',createdAt:stamp};
test('WEB-16 application details and revision-checked withdrawal',async({page})=>{
 await page.route('**/api/v1/web/sessions/current',r=>r.fulfill({json:candidate}));
 await page.route('**/api/v1/web/sessions/csrf',r=>r.fulfill({json:{requestToken:'synthetic'}}));
 let state={...web16App};let writes=0;
 await page.route(web16Api,r=>r.fulfill({json:state}));
 await page.route(web16Api+'/history',r=>r.fulfill({json:[{fromStatus:null,toStatus:'Submitted',occurredAt:stamp,revision:0},{fromStatus:'Submitted',toStatus:'Review',occurredAt:stamp,revision:1},{fromStatus:'Review',toStatus:'Interview',occurredAt:stamp,revision:2}]}));
 await page.route(web16Api+'/withdraw',r=>{writes++;expect(r.request().headers()['x-csrf-token']).toBe('synthetic');expect(r.request().postDataJSON()).toEqual({revision:2});state={...state,status:'Withdrawn',revision:3};return r.fulfill({json:state});});
 await page.goto(web16Path);
 await expect(page.getByRole('heading',{name:'قيد المراجعة',exact:true})).toBeVisible();
 await page.getByRole('link',{name:'سحب الطلب'}).click();
 await page.getByRole('link',{name:'إلغاء',exact:true}).click();await expect(page).toHaveURL(new RegExp(web16Path+'$'));expect(writes).toBe(0);
 await page.getByRole('link',{name:'سحب الطلب'}).click();await page.getByRole('button',{name:'تأكيد السحب'}).click();await expect(page.getByText('تم سحب الطلب.',{exact:false})).toBeVisible();expect(writes).toBe(1);
 await page.goto(web16Path+'/withdraw');await expect(page.getByRole('main').getByRole('alert')).toContainText('لا يمكن سحب الطلب');
});
test('WEB-16 interview confirmation and decline only through real supported commands',async({page})=>{
 await page.route('**/api/v1/web/sessions/current',r=>r.fulfill({json:candidate}));await page.route('**/api/v1/web/sessions/csrf',r=>r.fulfill({json:{requestToken:'synthetic'}}));
 await page.route(web16Api,r=>r.fulfill({json:web16App}));let i={...web16Interview};const commands:unknown[]=[];
 await page.route(web16Api+'/interviews',r=>r.fulfill({json:[i]}));
 await page.route(web16Api+'/interviews/'+i.id+'/response',r=>{const b=r.request().postDataJSON();commands.push(b);expect(b.revision).toBe(i.revision);i={...i,status:b.command==='Confirm'?'Confirmed':'Declined',revision:i.revision+1};return r.fulfill({json:i});});
 await page.goto(web16Path+'/interviews');await expect(page.getByText(i.instructions)).toBeVisible();
 await page.getByRole('button',{name:'تأكيد الموعد'}).click();await expect(page.getByText('مؤكدة',{exact:true})).toBeVisible();
 await page.getByRole('button',{name:'رفض الدعوة'}).click();await expect(page.getByText('مرفوضة',{exact:true})).toBeVisible();
 expect(commands).toEqual([{revision:0,command:'Confirm'},{revision:1,command:'Decline'}]);
 await expect(page.getByRole('button',{name:'تأكيد الموعد'})).toBeDisabled();
});
test('WEB-16 protects application ownership and rejects cross-application interview response',async({page})=>{
 let kind='Employer',reads=0;
 await page.route('**/api/v1/web/sessions/current',r=>r.fulfill({json:{...candidate,accountKind:kind}}));
 await page.route(web16Api,r=>{reads++;return r.fulfill({json:web16App});});
 await page.route(web16Api+'/interviews',r=>r.fulfill({json:[{...web16Interview,applicationId:job.id,instructions:'CROSS_APPLICATION_DATA'}]}));
 await page.goto(web16Path+'/interviews');await expect(page.getByRole('main').getByRole('alert')).toBeVisible();expect(reads).toBe(0);
 kind='Candidate';await page.reload();await expect(page.getByRole('main').getByRole('alert')).toContainText('تعذر تحميل المقابلات');await expect(page.getByText('CROSS_APPLICATION_DATA')).toHaveCount(0);
});
test('WEB-16 withdrawal conflict never confirms and rereads state',async({page})=>{
 await page.route('**/api/v1/web/sessions/current',r=>r.fulfill({json:candidate}));await page.route('**/api/v1/web/sessions/csrf',r=>r.fulfill({json:{requestToken:'synthetic'}}));
 let state={...web16App};let writes=0;await page.route(web16Api,r=>r.fulfill({json:state}));
 await page.route(web16Api+'/withdraw',r=>{writes++;state={...state,status:'Accepted',revision:3};return r.fulfill({status:409,json:{}});});
 await page.goto(web16Path+'/withdraw');await page.getByRole('button',{name:'تأكيد السحب'}).click();
 await expect(page.getByRole('button',{name:'تأكيد السحب'})).toBeDisabled();await page.getByRole('button',{name:'تحديث البيانات'}).click();
 await expect(page.getByRole('main').getByRole('alert')).toContainText('لا يمكن سحب الطلب');expect(writes).toBe(1);
});
test('WEB-16 job report retries identical UUID and body after uncertain response',async({page})=>{
 await page.route('**/api/v1/web/sessions/current',r=>r.fulfill({json:candidate}));await page.route('**/api/v1/web/sessions/csrf',r=>r.fulfill({json:{requestToken:'synthetic'}}));
 await page.route('**/api/v1/jobs/'+job.id,r=>r.fulfill({json:{...job,description:'اختبار',canonicalPath:'/jobs/'+job.id,structuredData:{}}}));
 const calls:unknown[]=[];await page.route('**/api/v1/web/reports/jobs/'+job.id,r=>{const b=r.request().postDataJSON();calls.push(b);expect(r.request().headers()['x-csrf-token']).toBe('synthetic');return calls.length===1?r.fulfill({status:503,json:{}}):r.fulfill({status:200,json:{id:b.reportId,jobId:job.id,status:'Submitted',createdAt:stamp}});});
 await page.goto('/jobs/'+job.id+'/report');await page.getByLabel('سبب البلاغ').fill('بلاغ اختباري');await page.getByLabel('نوع المخالفة').selectOption('Misleading');await page.getByLabel('تفاصيل إضافية').fill('تفاصيل اختبار');
 await expect(page.getByLabel('مرفق اختياري')).toBeDisabled();
 await page.getByRole('button',{name:'إرسال البلاغ'}).click();await expect(page.getByRole('main').getByRole('alert')).toContainText('تعذر تأكيد الإرسال');
 await page.getByRole('button',{name:'إعادة محاولة البلاغ نفسه'}).click();await expect(page.getByText('تم استلام البلاغ وإحالته إلى إدارة الربيع.',{exact:false})).toBeVisible();
 expect(calls).toHaveLength(2);expect(calls[0]).toEqual(calls[1]);
 expect(calls[0]).toMatchObject({category:'Misleading',description:'بلاغ اختباري\nتفاصيل اختبار'});
});
test('WEB-16 responsive screens stay within viewport and report limits reject before write',async({page})=>{
 await page.route('**/api/v1/web/sessions/current',r=>r.fulfill({json:candidate}));
 await page.route(web16Api,r=>r.fulfill({json:web16App}));
 await page.route(web16Api+'/history',r=>r.fulfill({json:[{fromStatus:null,toStatus:'Submitted',occurredAt:stamp,revision:0}]}));
 await page.route(web16Api+'/interviews',r=>r.fulfill({json:[web16Interview]}));
 await page.route('**/api/v1/jobs/'+job.id,r=>r.fulfill({json:{...job,description:'اختبار',canonicalPath:'/jobs/'+job.id,structuredData:{}}}));
 let writes=0;await page.route('**/api/v1/web/reports/jobs/'+job.id,r=>{writes++;return r.fulfill({status:500});});
 for(const [url,control] of [[web16Path,'سحب الطلب'],[web16Path+'/interviews','تأكيد الموعد'],[web16Path+'/withdraw','تأكيد السحب'],['/jobs/'+job.id+'/report','إرسال البلاغ']]){
  await page.goto(url);await expect(page.getByText(control,{exact:true})).toBeVisible();
  for(const width of [320,390,768,1440]){await page.setViewportSize({width,height:1024});expect(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth),url+' '+width).toBe(true);}
 }
 await page.getByLabel('سبب البلاغ').fill('ا'.repeat(1001));await page.getByLabel('نوع المخالفة').selectOption('Other');await page.getByLabel('تفاصيل إضافية').fill('ب'.repeat(1000));await page.getByRole('button',{name:'إرسال البلاغ'}).click();await expect(page.getByRole('main').getByRole('alert')).toContainText('2000');expect(writes).toBe(0);
});

const sectionRoot='/candidate/profile',profileApi='**/api/v1/web/candidate/profile',cvApi='**/api/v1/web/candidate/cvs';
const cvA={id:'12345678-1234-4234-8234-123456789c01',name:'سيرة اختبار.pdf',sizeBytes:12,status:'Quarantined',createdAt:stamp};
const cvB={...cvA,id:'12345678-1234-4234-8234-123456789c02',name:'بديل.pdf',status:'Clean'};
const pdfBytes=Buffer.from('%PDF-1.4\n123');
test('WEB-17 adds edits and removes experience without overwriting unrelated fields',async({page})=>{
 await page.route('**/api/v1/web/sessions/current',r=>r.fulfill({json:candidate}));await page.route('**/api/v1/web/sessions/csrf',r=>r.fulfill({json:{requestToken:'synthetic'}}));
 let snapshot={...profile};let writes=0;
 await page.route(profileApi,r=>{if(r.request().method()==='GET')return r.fulfill({json:snapshot});const b=r.request().postDataJSON();expect(b.version).toBe(snapshot.version);expect(b.summary).toBe(profile.summary);expect(b.education).toEqual(profile.education);expect(b.preferences).toEqual(profile.preferences);expect(b.skills).toEqual(profile.skills);expect(r.request().headers()['x-csrf-token']).toBe('synthetic');expect(b.displayName).toBeUndefined();writes++;snapshot={...snapshot,...b,version:snapshot.version+1};return r.fulfill({json:snapshot});});
 await page.goto(sectionRoot+'/experience');await page.getByLabel('المسمى الوظيفي',{exact:true}).fill('مهندس اختبار');await page.getByLabel('اسم الشركة').fill('جهة اختبار');await page.getByLabel('تاريخ البداية').fill('2022-01-01');await page.getByLabel('تاريخ النهاية').fill('2023-01-01');await page.getByLabel('وصف المسؤوليات').fill('اختبارات');
 await page.getByRole('button',{name:'حفظ الخبرة'}).click();await expect(page.getByText('تم حفظ التعديلات.')).toBeVisible();expect(snapshot.experience).toHaveLength(2);
 await page.getByRole('button',{name:'تعديل 2'}).click();await page.getByLabel('المسمى الوظيفي',{exact:true}).fill('مهندس برمجيات');await page.getByRole('button',{name:'حفظ الخبرة'}).click();await expect(page.getByText('مهندس برمجيات · جهة اختبار')).toBeVisible();
 await page.getByRole('button',{name:'تعديل 2'}).click();await page.getByRole('button',{name:'حذف السجل المحدد'}).click();await page.getByRole('button',{name:'تأكيد حذف السجل'}).click();await expect(page.getByText('السجلات المحفوظة (1/30)')).toBeVisible();expect(snapshot.experience).toEqual(profile.experience);expect(writes).toBe(3);
});
test('WEB-17 education validates exact dates and preserves existing profile',async({page})=>{
 await page.route('**/api/v1/web/sessions/current',r=>r.fulfill({json:candidate}));await page.route('**/api/v1/web/sessions/csrf',r=>r.fulfill({json:{requestToken:'synthetic'}}));let writes=0;
 await page.route(profileApi,r=>{if(r.request().method()==='GET')return r.fulfill({json:profile});const b=r.request().postDataJSON();writes++;expect(b.experience).toEqual(profile.experience);expect(b.education).toEqual([{institution:'جامعة اختبار',qualification:'بكالوريوس',start:'2020-09-01',end:'2024-06-01'}]);return r.fulfill({json:{...profile,...b,version:4}});});
 await page.goto(sectionRoot+'/education');await page.getByLabel('المؤسسة التعليمية').fill('جامعة اختبار');await page.getByLabel('المؤهل أو الشهادة').fill('بكالوريوس');await page.getByLabel('تاريخ بدء الدراسة').fill('2020-09-01');await page.getByLabel('تاريخ التخرج (اختياري)').fill('2019-01-01');await page.getByRole('button',{name:'حفظ المؤهل'}).click();await expect(page.getByRole('main').getByRole('alert')).toContainText('التواريخ');expect(writes).toBe(0);
 await page.getByLabel('تاريخ التخرج (اختياري)').fill('2024-06-01');await page.getByRole('button',{name:'حفظ المؤهل'}).click();await expect(page.getByText('تم حفظ التعديلات.')).toBeVisible();expect(writes).toBe(1);
});
test('WEB-17 preferences reject duplicate skills and preserve legacy remote when unclassified',async({page})=>{
 await page.route('**/api/v1/web/sessions/current',r=>r.fulfill({json:candidate}));await page.route('**/api/v1/web/sessions/csrf',r=>r.fulfill({json:{requestToken:'synthetic'}}));
 const original={...profile,preferences:{...profile.preferences,workMode:null}};let writes=0;
 await page.route(profileApi,r=>{if(r.request().method()==='GET')return r.fulfill({json:original});const b=r.request().postDataJSON();writes++;expect(b.skills).toEqual(['C#','SQL']);expect(b.preferences).toMatchObject({workMode:null,remote:true,desiredTitle:'Developer'});expect(b.experience).toEqual(profile.experience);return r.fulfill({json:{...original,...b,version:4}});});
 await page.goto(sectionRoot+'/preferences');await expect(page.getByLabel('نمط العمل')).toHaveValue('');await page.getByLabel('المهارات',{exact:true}).fill('SQL, sql');await page.getByRole('button',{name:'حفظ التفضيلات'}).click();await expect(page.getByRole('main').getByRole('alert')).toBeVisible();expect(writes).toBe(0);
 await page.getByLabel('المهارات',{exact:true}).fill('C#, SQL');await page.getByRole('button',{name:'حفظ التفضيلات'}).click();await expect(page.getByText('تم حفظ التعديلات.')).toBeVisible();expect(writes).toBe(1);
});
test('WEB-17 profile conflict blocks retry until reloaded; employer cannot read sections',async({page})=>{
 let kind='Employer',reads=0,writes=0,version=3;
 await page.route('**/api/v1/web/sessions/current',r=>r.fulfill({json:{...candidate,accountKind:kind}}));await page.route('**/api/v1/web/sessions/csrf',r=>r.fulfill({json:{requestToken:'synthetic'}}));
 await page.route(profileApi,r=>{if(r.request().method()==='GET'){reads++;return r.fulfill({json:{...profile,version}});}writes++;version=4;return r.fulfill({status:409,json:{}});});
 await page.goto(sectionRoot+'/preferences');await expect(page.getByRole('main').getByRole('alert')).toBeVisible();expect(reads).toBe(0);kind='Candidate';await page.reload();await page.getByRole('button',{name:'حفظ التفضيلات'}).click();await expect(page.getByRole('main').getByRole('alert')).toContainText('تغيرت نسخة الملف');await expect(page.getByRole('button',{name:'حفظ التفضيلات'})).toBeDisabled();await page.getByRole('button',{name:'إعادة تحميل البيانات'}).click();await expect(page.getByRole('button',{name:'حفظ التفضيلات'})).toBeEnabled();expect(writes).toBe(1);
});
test('WEB-17 CV quarantine prevents download, rescan then download and replace uses new identity',async({page})=>{
 await page.route('**/api/v1/web/sessions/current',r=>r.fulfill({json:candidate}));await page.route('**/api/v1/web/sessions/csrf',r=>r.fulfill({json:{requestToken:'synthetic'}}));
 let rows=[{...cvA}];let downloads=0,replaces=0;
 await page.route(cvApi,r=>r.fulfill({json:rows}));
 await page.route(cvApi+'/'+cvA.id+'/rescan',r=>{rows=[{...cvA,status:'Clean'}];return r.fulfill({json:rows[0]});});
 await page.route(cvApi+'/'+cvA.id+'/download',r=>{downloads++;return r.fulfill({contentType:'application/pdf',body:pdfBytes});});
 await page.route(cvApi+'/'+cvA.id,r=>{expect(r.request().method()).toBe('PUT');expect(r.request().headers()['x-csrf-token']).toBe('synthetic');expect(decodeURIComponent(r.request().headers()['x-file-name'])).toBe(cvB.name);replaces++;rows=[cvB];return r.fulfill({status:201,json:cvB});});
 await page.goto(sectionRoot+'/cvs');await page.getByRole('button',{name:/سيرة اختبار.pdf/}).click();await expect(page.getByRole('button',{name:'تنزيل',exact:true})).toBeDisabled();expect(downloads).toBe(0);
 await page.getByRole('button',{name:'إعادة الفحص'}).click();await expect(page.getByRole('button',{name:'تنزيل',exact:true})).toBeEnabled();const download=page.waitForEvent('download');await page.getByRole('button',{name:'تنزيل',exact:true}).click();await download;expect(downloads).toBe(1);
 await page.getByLabel('رفع سيرة ذاتية').setInputFiles({name:cvB.name,mimeType:'application/pdf',buffer:pdfBytes});await page.getByRole('button',{name:'استبدال بالملف المحدد'}).click();await page.getByRole('button',{name:'تأكيد العملية'}).click();await expect(page.getByRole('button',{name:/بديل.pdf/})).toBeVisible();expect(replaces).toBe(1);
});
test('WEB-17 CV upload validates content, delete conflict retains list and no duplicate upload',async({page})=>{
 await page.route('**/api/v1/web/sessions/current',r=>r.fulfill({json:candidate}));await page.route('**/api/v1/web/sessions/csrf',r=>r.fulfill({json:{requestToken:'synthetic'}}));
 let rows=[{...cvA,status:'Clean'}],uploads=0,deletes=0;
 await page.route(cvApi,r=>{if(r.request().method()==='GET')return r.fulfill({json:rows});uploads++;rows=[...rows,cvB];return r.fulfill({status:201,json:cvB});});
 await page.route(cvApi+'/'+cvA.id,r=>{deletes++;return r.fulfill({status:409,json:{}});});
 await page.goto(sectionRoot+'/cvs');await page.getByLabel('رفع سيرة ذاتية').setInputFiles({name:'invalid.pdf',mimeType:'application/pdf',buffer:Buffer.from('not a PDF')});await page.getByRole('button',{name:'رفع ملف'}).click();await expect(page.getByRole('main').getByRole('alert')).toBeVisible();expect(uploads).toBe(0);
 await page.getByRole('button',{name:'تحديث قائمة الملفات'}).click();await expect(page.getByLabel('رفع سيرة ذاتية')).toBeEnabled();await page.getByLabel('رفع سيرة ذاتية').setInputFiles({name:cvB.name,mimeType:'application/pdf',buffer:pdfBytes});await page.getByRole('button',{name:'رفع ملف'}).click();await expect(page.getByRole('button',{name:/بديل.pdf/})).toBeVisible();expect(uploads).toBe(1);
 await page.getByRole('button',{name:/سيرة اختبار.pdf/}).click();await page.getByRole('button',{name:'حذف الملف',exact:true}).click();await page.getByRole('button',{name:'تأكيد العملية'}).click();await expect(page.getByRole('main').getByRole('alert')).toContainText('مستخدم');expect(deletes).toBe(1);await expect(page.getByRole('button',{name:'حذف الملف',exact:true})).toBeDisabled();
});
test('WEB-17 successful delete, identity change and responsive layouts',async({page})=>{
 let changed=false,writes=0;
 await page.route('**/api/v1/web/sessions/current',r=>r.fulfill({json:{...candidate,...(changed?{sessionId:'other-session'}:{})}}));
 await page.route('**/api/v1/web/sessions/csrf',r=>r.fulfill({json:{requestToken:'synthetic'}}));
 await page.route(profileApi,r=>{if(r.request().method()==='PUT')writes++;return r.fulfill({json:profile});});
 let rows=[{...cvA,status:'Clean'}];await page.route(cvApi,r=>r.fulfill({json:rows}));
 await page.route(cvApi+'/'+cvA.id,r=>{expect(r.request().method()).toBe('DELETE');rows=[];return r.fulfill({status:204});});
 for(const [mode,control] of [['cvs','رفع ملف'],['experience','حفظ الخبرة'],['education','حفظ المؤهل'],['preferences','حفظ التفضيلات']]){
  await page.goto(sectionRoot+'/'+mode);await expect(page.getByRole('button',{name:control})).toBeVisible();
  for(const width of [320,390,768,1440]){await page.setViewportSize({width,height:1024});expect(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth),mode+' '+width).toBe(true);}
 }
 await page.goto(sectionRoot+'/cvs');await page.getByRole('button',{name:/سيرة اختبار.pdf/}).click();await page.getByRole('button',{name:'حذف الملف',exact:true}).click();await page.getByRole('button',{name:'تأكيد العملية'}).click();await expect(page.getByText('تم حذف الملف.')).toBeVisible();await expect(page.getByText('لا توجد مستندات بعد.',{exact:false})).toBeVisible();
 await page.goto(sectionRoot+'/preferences');await expect(page.getByRole('button',{name:'حفظ التفضيلات'})).toBeEnabled();changed=true;await page.getByRole('button',{name:'حفظ التفضيلات'}).click();await expect(page.getByRole('main').getByRole('alert')).toBeVisible();expect(writes).toBe(0);
});
