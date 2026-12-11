import {test,expect} from '@playwright/test';
import {PNG} from 'pngjs';
import pixelmatch from 'pixelmatch';
import fs from 'node:fs';
import path from 'node:path';
import {pathToFileURL} from 'node:url';
import {createHash} from 'node:crypto';

const stamp='2026-01-01T00:00:00.123456Z';
const id='22222222-2222-4222-8222-222222222222',cvId='44444444-4444-4444-8444-444444444444';
const jobs=[
 {id,title:'مطوّر برمجيات',city:'صنعاء',workMode:null,employmentType:'FullTime'},
 {id:'33333333-3333-4333-8333-333333333333',title:'محاسب مالي',city:'عدن',workMode:null,employmentType:'FullTime'},
 {id:'55555555-5555-4555-8555-555555555555',title:'مصمم تجربة مستخدم',city:'',workMode:'Remote',employmentType:'PartTime'},
 {id:'88888888-8888-4888-8888-888888888888',title:'مسؤول تسويق',city:'تعز',workMode:null,employmentType:'FullTime'}
].map(x=>({...x,publishedAt:stamp,expiresAt:null,category:null,minimumExperienceYears:null}));
const detail={...jobs[0],expiresAt:'2026-12-31T00:00:00Z',description:'نبحث عن مطوّر برمجيات شغوف للانضمام إلى فريقنا وبناء منتجات رقمية حديثة.\nالمهام والمسؤوليات\nتطوير وصيانة التطبيقات\nتحسين الأداء وجودة البرمجيات\nالتعاون مع فرق التصميم والمنتج\nالمتطلبات\nخبرة في تطوير البرمجيات وقواعد البيانات\nمهارات حل المشكلات والعمل ضمن فريق\nالقدرة على التعلم والتطوير المستمر\nالمزايا\nبيئة عمل مرنة · فرص نمو مهني · تدريب مستمر',canonicalPath:'/jobs/'+id,structuredData:{}};
for(const node of ['1-15','1-73','1-128','1-159','1-186','1-207','1-233','1-262','1-289','1-310','14-4983','14-5076']){
 test('source-derived visual measurement '+node,async({page,browser},info)=>{
  const dir=process.env.FIGMA_SVG_DIR;test.skip(!dir,'Source-derived SVG references required; this is not acceptance');
  const source=path.resolve(dir!,node+'.svg'),bytes=fs.readFileSync(source);
  await page.route('**/api/v1/jobs?*',r=>r.fulfill({json:{items:node==='1-15'?jobs.slice(0,3).reverse():jobs,next:null}}));
  await page.route('**/api/v1/jobs/'+id,r=>r.fulfill({json:detail}));
  await page.route('**/api/v1/web/sessions/current',r=>r.fulfill({json:{sessionId:'synthetic-session',userId:'synthetic-user',accountKind:'Candidate',accessExpiresAt:'2027-01-01T00:00:00Z',expiresAt:'2027-01-01T00:00:00Z'}}));
  await page.route('**/api/v1/web/candidate/cvs',r=>r.fulfill({json:[{id:cvId,name:'synthetic.pdf',sizeBytes:100,status:'Clean',createdAt:stamp}]}));
  await page.route('**/api/v1/web/sessions/csrf',r=>r.fulfill({json:{requestToken:'synthetic'}}));
  await page.route('**/api/v1/web/candidate/jobs/'+id+'/applications',r=>r.fulfill({status:201,json:{id:'synthetic-receipt',jobId:id,submittedAt:stamp}}));
  await page.route('**/api/v1/web/candidate/applications?*',r=>r.fulfill({json:{items:jobs.slice(0,3).map((j,i)=>({id:j.id,jobId:j.id,jobTitle:j.title,status:['Review','Submitted','Interview'][i],revision:1,createdAt:stamp,updatedAt:stamp,availability:'Available'})),next:null}}));
  await page.route('**/api/v1/web/candidate/saved-jobs?*',r=>r.fulfill({json:{items:jobs.slice(0,3).map(j=>({jobId:j.id,savedAt:stamp,availability:'Available',job:j})),next:null}}));
  await page.route('**/api/v1/web/candidate/profile',r=>r.fulfill({json:{version:0,displayName:'اسم تجريبي',headline:null,summary:null,city:null,experience:[],education:[],skills:[],preferences:{remote:false,workMode:null}}}));
  await page.route('**/api/v1/web/sessions/',r=>r.fulfill({json:[{sessionId:'synthetic-session',userId:'synthetic-user',accountKind:'Candidate',accessExpiresAt:'2027-01-01T00:00:00Z',expiresAt:'2027-01-01T00:00:00Z'},{sessionId:'synthetic-other',userId:'synthetic-user',accountKind:'Candidate',accessExpiresAt:'2027-01-01T00:00:00Z',expiresAt:'2027-01-01T00:00:00Z'}]}));
  await page.goto(node==='14-5076'?'/account/security':node==='14-4983'?'/confirm-email':node==='1-262'?'/candidate/profile':node==='1-289'?'/login':node==='1-310'?'/register':node==='1-207'?'/candidate/applications':node==='1-233'?'/candidate/saved-jobs':node==='1-15'?'/':node==='1-73'?'/jobs':node==='1-128'?'/jobs/'+id:'/jobs/'+id+'/apply');
  if(node==='1-159'||node==='1-186'){await expect(page.getByRole('combobox').locator('option').filter({hasText:'synthetic.pdf'})).toBeAttached();if(node==='1-186'){await page.getByRole('combobox').selectOption(cvId);await page.getByRole('checkbox').check();await page.getByRole('button',{name:'إرسال الطلب'}).click();await expect(page.getByRole('heading',{name:'تم إرسال طلبك بنجاح'})).toBeVisible();}}
  else if(node==='14-5076')await expect(page.getByRole('heading',{name:'الجلسة الحالية'})).toBeVisible();
  else if(node==='1-262')await expect(page.getByRole('button',{name:'حفظ التعديلات'})).toBeVisible();
  else if(node==='1-289'||node==='1-310'||node==='14-4983')await expect(page.getByLabel(node==='14-4983'?'كلمة المرور النهائية':'كلمة المرور',{exact:true})).toBeVisible();
  else await expect(page.getByRole('heading',{name:'مطوّر برمجيات',exact:true})).toBeVisible();
  await page.evaluate(()=>document.fonts.ready);await page.locator('img[src="/assets/brand.svg"]').evaluate(e=>(e as HTMLImageElement).decode());
  // Compare stable DOM rectangles to the source layer coordinates, not just full-page pixels.
  const bounds=async(locator:ReturnType<typeof page.locator>,expected:number[])=>{
   const b=await locator.boundingBox();expect(b).not.toBeNull();
   for(const [i,v] of [b!.x,b!.y,b!.width,b!.height].entries())expect(Math.abs(v-expected[i])).toBeLessThanOrEqual(1);
  };
  await bounds(page.locator('header'),[0,0,1440,88]);
  if(node==='1-15'){
   await bounds(page.getByRole('textbox',{name:'المسمى الوظيفي أو المهارة'}),[954,322,370,54]);
   await bounds(page.getByRole('textbox',{name:'المدينة أو العمل عن بُعد'}),[622,322,320,54]);
   await bounds(page.getByRole('button',{name:'ابحث الآن'}),[456,325,150,48]);
  }else if(node==='1-73'){
   await bounds(page.getByRole('textbox',{name:'المسمى الوظيفي'}),[696,203,680,54]);
   await bounds(page.locator('main details').first(),[1068,362,288,54]);
   await bounds(page.getByRole('button',{name:'تطبيق الفلاتر'}),[1068,762,288,48]);
   await bounds(page.locator('main article').first(),[64,326,470,148]);
  }else if(node==='1-128'){
   await bounds(page.locator('[data-figma-node="1:150"]'),[428,225,948,680]);
   await bounds(page.locator('[data-figma-node="1:142"]'),[64,225,340,320]);
  }else if(node==='1-159'){
   await bounds(page.locator('[data-figma-node="1:171"]'),[370,126,700,760]);
   await bounds(page.getByRole('combobox'),[410,517,620,54]);
   await bounds(page.getByRole('textbox',{name:'رسالة تعريفية (اختياري)'}),[410,599,620,54]);
   await bounds(page.getByRole('button',{name:'إرسال الطلب'}),[410,706,620,48]);
  }else if(node==='1-262'||node==='1-289'||node==='1-310'){
   const [panel,button,y,fields]=node==='1-262'?['1:274','حفظ التعديلات',706,4] as const:node==='1-289'?['1:301','تسجيل الدخول',460,2] as const:['1:322','إنشاء حساب',624,4] as const;
   await bounds(page.locator('[data-figma-node="'+panel+'"]'),[370,126,700,760]);
   await bounds(page.getByRole('button',{name:button}),[410,y,620,48]);
   for(let i=0;i<fields;i++)await bounds(page.locator('main input').nth(i),[410,271+i*82,620,54]);
  }else if(node==='14-5076'){
   await bounds(page.locator('aside'),[1192,88,248,936]);
   for(let i=0;i<3;i++)await bounds(page.locator('main article').nth(i),[40,282+i*136,1100,120]);
   await bounds(page.getByRole('button',{name:'إنهاء الجلسات الأخرى'}),[40,708,240,48]);
  }else if(node==='14-4983'){
   await bounds(page.locator('main h1'),[345,116,750,41]);
   await bounds(page.locator('main form').locator('..'),[345,222,750,300]);
   await bounds(page.locator('main h2'),[375,240,690,24]);
   await bounds(page.locator('#confirmation-token'),[375,306,690,54]);
  }else if(node==='1-207'){
   for(let i=0;i<3;i++)await bounds(page.locator('main article').nth(i),[300,220+i*130,840,110]);
  }else if(node==='1-233'){
   for(let i=0;i<3;i++)await bounds(page.locator('main article').nth(i),[64+i*442,230,428,148]);
  }else{
   await bounds(page.locator('[data-figma-node="1:198"]'),[370,180,700,480]);
   await bounds(page.getByRole('link',{name:'متابعة طلباتي'}),[530,484,380,48]);
   await bounds(page.getByRole('link',{name:'العودة إلى الوظائف'}),[530,548,380,48]);
  }
  const geometry=await page.locator('main,header,main h1,main h2,main h3,main input,main select,main button,main article,main aside,main section,main details,main a,[data-figma-node]').evaluateAll(nodes=>nodes.map(e=>{const b=e.getBoundingClientRect();return {node:e.getAttribute('data-figma-node'),tag:e.tagName,text:(e.textContent??'').trim().slice(0,100),x:b.x,y:b.y,width:b.width,height:b.height}}).filter(e=>e.width>0&&e.height>0));
  fs.writeFileSync(info.outputPath('geometry.json'),JSON.stringify(geometry,null,2));
  const actual=PNG.sync.read(await page.screenshot({path:info.outputPath('actual.png'),animations:'disabled'}));
  const ref=await browser.newPage({viewport:{width:1440,height:1024},deviceScaleFactor:1});
  let expected:PNG;try{await ref.goto(pathToFileURL(source).href);expected=PNG.sync.read(await ref.screenshot({path:info.outputPath('reconstructed.png')}));}finally{await ref.close();}
  expect([actual.width,actual.height]).toEqual([expected.width,expected.height]);
  const diff=new PNG({width:1440,height:1024});
  const differing=pixelmatch(expected.data,actual.data,diff.data,1440,1024,{threshold:0,includeAA:true});
  const report={node,reference:'reconstructed canvas.fig SVG (not native Figma export)',sha256:createHash('sha256').update(bytes).digest('hex'),differing,total:1474560,matchingPercent:100*(1-differing/1474560),acceptance:'NOT_APPROVED'};
  fs.writeFileSync(info.outputPath('diff.png'),PNG.sync.write(diff));fs.writeFileSync(info.outputPath('report.json'),JSON.stringify(report,null,2));console.log(JSON.stringify(report));
 });
}

for(const node of ['21-871','21-961']){
 test('WEB-11 source-derived visual measurement '+node,async({page,browser},info)=>{
  const dir=process.env.FIGMA_SVG_DIR;test.skip(!dir,'Source-derived SVG required');
  const source=path.resolve(dir!,node+'.svg'),bytes=fs.readFileSync(source);
  const root='/employer/staffing-requests',api='**/api/v1/web/employer/staffing-requests';
  const items=['مطوّر برمجيات','محاسب','مسؤول تسويق'].map((title,i)=>({id:'12345678-1234-4234-8234-'+String(i+1).padStart(12,'0'),organizationId:'12345678-1234-4234-8234-123456789abd',title,headcount:i===0?2:1,city:i===0?'صنعاء':i===1?'عدن':'',employmentType:'FullTime',requirements:'متطلبات اختبار اصطناعية',status:['UnderReview','Approved','NeedsInformation'][i],revision:2,createdAt:'2026-12-08T00:00:00Z',updatedAt:'2026-12-08T00:00:00Z',clarificationMessage:null,workMode:i===2?'Remote':null}));
  await page.route('**/api/v1/web/sessions/current',r=>r.fulfill({json:{sessionId:'synthetic-session',userId:'synthetic-user',accountKind:'Employer',accessExpiresAt:'2027-01-01T00:00:00Z',expiresAt:'2027-01-01T00:00:00Z'}}));
  await page.route(api,r=>r.fulfill({json:items}));
  await page.route(api+'/'+items[0].id,r=>r.fulfill({json:items[0]}));
  await page.goto(node==='21-871'?root:root+'/'+items[0].id);
  await expect(node==='21-871'?page.getByRole('link',{name:/مطوّر برمجيات/}):page.getByRole('heading',{name:'آخر تحديث من الإدارة'})).toBeVisible();
  await page.evaluate(()=>document.fonts.ready);
  await page.locator('img[src="/assets/brand.svg"]').evaluate(e=>(e as HTMLImageElement).decode());
  const geometry=await page.locator('header,aside,main h1,main input,main button,main section,main article,main section a').evaluateAll(nodes=>nodes.map(e=>{const b=e.getBoundingClientRect();return {tag:e.tagName,node:e.getAttribute('data-figma-node'),text:(e.textContent??'').trim().slice(0,80),bounds:[b.x,b.y,b.width,b.height]}}));
  fs.writeFileSync(info.outputPath('geometry.json'),JSON.stringify(geometry,null,2));
  const bounds=async(locator:ReturnType<typeof page.locator>,expected:number[])=>{
   const b=await locator.boundingBox();expect(b).not.toBeNull();
   for(const [i,v] of [b!.x,b!.y,b!.width,b!.height].entries())expect(Math.abs(v-expected[i])).toBeLessThanOrEqual(1);
  };
  await bounds(page.locator('header'),[0,0,1440,88]);
  await bounds(page.locator('aside'),[1192,88,248,936]);
  await bounds(page.locator('main h1'),[40,116,1100,41]);
  if(node==='21-871'){
   await bounds(page.getByRole('textbox',{name:'ابحث في طلباتي'}),[240,222,900,54]);
   await bounds(page.getByRole('button',{name:'طلب احتياج جديد'}),[40,225,180,48]);
   await bounds(page.locator('[data-figma-node="21:900"]'),[40,310,1100,330]);
   for(let i=0;i<3;i++)await bounds(page.locator('main section a').nth(i),[60,366+i*80,1060,68]);
  }else{
   for(let i=0;i<3;i++)await bounds(page.locator('main article').nth(i),[40,230+i*140,1100,120]);
   await bounds(page.getByRole('button',{name:'التواصل بشأن الطلب'}),[40,690,240,48]);
  }
  const actual=PNG.sync.read(await page.screenshot({path:info.outputPath('actual.png'),animations:'disabled'}));
  const ref=await browser.newPage({viewport:{width:1440,height:1024},deviceScaleFactor:1});
  let expected:PNG;try{await ref.goto(pathToFileURL(source).href);expected=PNG.sync.read(await ref.screenshot({path:info.outputPath('reconstructed.png')}));}finally{await ref.close();}
  const diff=new PNG({width:1440,height:1024});
  const differing=pixelmatch(expected.data,actual.data,diff.data,1440,1024,{threshold:0,includeAA:true});
  const report={node,reference:'source-derived SVG, not native Figma export',sha256:createHash('sha256').update(bytes).digest('hex'),differing,total:1474560,matchingPercent:100*(1-differing/1474560),acceptance:'NOT_APPROVED'};
  fs.writeFileSync(info.outputPath('diff.png'),PNG.sync.write(diff));fs.writeFileSync(info.outputPath('report.json'),JSON.stringify(report,null,2));console.log(JSON.stringify(report));console.log(JSON.stringify(geometry));
 });
}

for(const node of ['21-917','21-1003','21-1041','21-1073']){
 test('WEB-12 source-derived visual measurement '+node,async({page,browser},info)=>{
  const dir=process.env.FIGMA_SVG_DIR;test.skip(!dir,'Source-derived SVG required');
  const source=path.resolve(dir!,node+'.svg'),bytes=fs.readFileSync(source);
  const root='/employer/staffing-requests',api='**/api/v1/web/employer/staffing-requests';
  const item={id:'12345678-1234-4234-8234-123456789abc',organizationId:'12345678-1234-4234-8234-123456789abd',title:'مطوّر برمجيات',headcount:2,city:'صنعاء',employmentType:'FullTime',requirements:'متطلبات اختبار',status:'NeedsInformation',revision:2,createdAt:stamp,updatedAt:stamp,clarificationMessage:'ملاحظات الإدارة: يرجى توضيح الخبرة',workMode:null};
  await page.route('**/api/v1/web/sessions/current',r=>r.fulfill({json:{sessionId:'synthetic-session',userId:'synthetic-user',accountKind:'Employer',accessExpiresAt:'2027-01-01T00:00:00Z',expiresAt:'2027-01-01T00:00:00Z'}}));
  await page.route('**/api/v1/web/sessions/csrf',r=>r.fulfill({json:{requestToken:'synthetic'}}));
  await page.route('**/api/v1/web/employer/organizations',r=>r.fulfill({json:[{id:item.organizationId,name:'جهة عمل اختبارية',status:'Verified',version:1,createdAt:stamp}]}));
  await page.route(api+'/'+item.id,r=>r.fulfill({json:item}));
  await page.route(api,r=>r.fulfill({status:201,json:{...item,status:'Submitted',revision:0}}));
  await page.goto(node==='21-1003'?root+'/'+item.id+'/clarify':node==='21-1073'?root+'/'+item.id+'/cancel':root+'/new');
  if(node==='21-1041'){
   await page.getByLabel('المسمى المطلوب',{exact:true}).fill('مطوّر برمجيات');await page.getByLabel('العدد المطلوب').fill('2');await page.getByLabel('المدينة',{exact:true}).fill('صنعاء');await page.getByLabel('نوع الدوام',{exact:true}).selectOption('FullTime');await page.getByLabel('المتطلبات والملاحظات').fill('متطلبات اختبار');await page.getByRole('button',{name:'إرسال طلب الاحتياج'}).click();await expect(page.getByRole('heading',{name:'تم استلام طلب الاحتياج'})).toBeVisible();
  }else await expect(page.getByRole('heading',{name:'البيانات المطلوبة'})).toBeVisible();
  await page.evaluate(()=>document.fonts.ready);await page.locator('img[src="/assets/brand.svg"]').evaluate(e=>(e as HTMLImageElement).decode());
  const geometry=await page.locator('header,aside,main h1,main h2,main form,main input,main select,main textarea,main button,main section,main section a').evaluateAll(nodes=>nodes.map(e=>{const b=e.getBoundingClientRect();return {tag:e.tagName,node:e.getAttribute('data-figma-node'),text:(e.textContent??'').trim().slice(0,80),bounds:[b.x,b.y,b.width,b.height]}}));
  fs.writeFileSync(info.outputPath('geometry.json'),JSON.stringify(geometry,null,2));
  const bounds=async(locator:ReturnType<typeof page.locator>,expected:number[])=>{const b=await locator.boundingBox();expect(b).not.toBeNull();for(const [i,v] of [b!.x,b!.y,b!.width,b!.height].entries())expect(Math.abs(v-expected[i]),JSON.stringify({actual:b,expected})).toBeLessThanOrEqual(1);};
  await bounds(page.locator('header'),[0,0,1440,88]);await bounds(page.locator('aside'),[1192,88,248,936]);await bounds(page.locator('main h1'),[40,116,1100,41]);
  if(node==='21-1041'){
   await bounds(page.locator('[data-figma-node="21:1066"]'),[240,240,710,440]);
   await bounds(page.getByRole('link',{name:'متابعة طلباتي'}),[395,560,400,48]);
  }else{
   const height=node==='21-917'?618:node==='21-1003'?430:336;
   const button=node==='21-917'?'إرسال طلب الاحتياج':node==='21-1003'?'إرسال الاستكمال':'إرسال طلب الإلغاء';
   await bounds(page.locator('main form'),[220,225,750,height]);
   await bounds(page.locator('main form h2'),[250,243,690,24]);
   const fields=node==='21-917'?['اسم جهة العمل','المسمى المطلوب','العدد المطلوب','المتطلبات والملاحظات']:node==='21-1003'?['ملاحظات الإدارة','التوضيح المطلوب','مرفق اختياري']:['سبب طلب الإلغاء','ملاحظات إضافية (اختياري)'];
   for(let i=0;i<fields.length;i++)await bounds(page.getByLabel(fields[i],{exact:true}),[250,309+94*(node==='21-917'&&i===3?4:i),690,54]);

   await bounds(page.getByRole('button',{name:button}),[250,225+height-76,690,48]);
  }
  const actual=PNG.sync.read(await page.screenshot({path:info.outputPath('actual.png'),animations:'disabled'}));
  const ref=await browser.newPage({viewport:{width:1440,height:1024},deviceScaleFactor:1});
  let expected:PNG;try{await ref.goto(pathToFileURL(source).href);expected=PNG.sync.read(await ref.screenshot({path:info.outputPath('reconstructed.png')}));}finally{await ref.close();}
  const diff=new PNG({width:1440,height:1024});const differing=pixelmatch(expected.data,actual.data,diff.data,1440,1024,{threshold:0,includeAA:true});
  const report={node,reference:'source-derived SVG, not native Figma export',sha256:createHash('sha256').update(bytes).digest('hex'),differing,total:1474560,matchingPercent:100*(1-differing/1474560),acceptance:'NOT_APPROVED'};
  fs.writeFileSync(info.outputPath('diff.png'),PNG.sync.write(diff));fs.writeFileSync(info.outputPath('report.json'),JSON.stringify(report,null,2));console.log(JSON.stringify(report));
 });
}

for(const node of ['21-1108','21-1150','21-1194','21-1240']){
 test('WEB-13 source-derived visual measurement '+node,async({page,browser},info)=>{
  const dir=process.env.FIGMA_SVG_DIR;test.skip(!dir,'Source-derived SVG required');
  const source=path.resolve(dir!,node+'.svg'),bytes=fs.readFileSync(source);
  const root='/employer/staffing-requests',api='**/api/v1/web/employer/staffing-requests';
  const id='12345678-1234-4234-8234-123456789abc',org='12345678-1234-4234-8234-123456789abd';
  const item={id,organizationId:org,title:'مطوّر برمجيات',headcount:2,city:'صنعاء',employmentType:'FullTime',requirements:'متطلبات اختبار',status:'NeedsInformation',revision:2,createdAt:stamp,updatedAt:stamp,clarificationMessage:'ملاحظات الإدارة',workMode:null};
  const uid=(i:number)=>'12345678-1234-4234-8234-'+String(i).padStart(12,'0');
  await page.route('**/api/v1/web/sessions/current',r=>r.fulfill({json:{sessionId:'synthetic-session',userId:'synthetic-user',accountKind:'Employer',accessExpiresAt:'2027-01-01T00:00:00Z',expiresAt:'2027-01-01T00:00:00Z'}}));
  await page.route(api+'/'+id,r=>r.fulfill({json:item}));
  await page.route(api+'/'+id+'/messages*',r=>r.fulfill({json:{items:[{id:uid(1),requestId:id,senderRole:'Staff',body:'يرجى توضيح نطاق الخبرة للطلب',createdAt:stamp},{id:uid(2),requestId:id,senderRole:'Employer',body:'تم تجهيز التفاصيل المطلوبة',createdAt:stamp}],next:null}}));
  await page.route('**/api/v1/web/employer/organizations',r=>r.fulfill({json:[{id:org,name:'جهة عمل اختبارية',status:'Verified',version:1,createdAt:stamp,contactEmail:'test@example.invalid',contactPhone:'+967700000000',city:'صنعاء',website:null}]}));
  await page.route('**/api/v1/web/notifications?*',r=>r.fulfill({json:{items:['استلام احتياجك','طلب استكمال','تم اعتماد الاحتياج'].map((body,i)=>({id:uid(i+3),type:'Staffing.Message',body,applicationId:null,createdAt:stamp,readAt:i===2?stamp:null})),next:null,unreadCount:2}}));
  await page.goto(node==='21-1108'?root+'/'+id+'/messages':node==='21-1150'?'/employer/organizations':node==='21-1194'?'/employer/notifications':'/employer/organizations/new');
  if(node==='21-1108')await expect(page.getByRole('heading',{name:'رسالة جديدة'})).toBeVisible();
  else if(node==='21-1194')await expect(page.getByRole('button',{name:/استلام احتياجك/})).toBeVisible();
  else await expect(page.getByRole('heading',{name:'البيانات المطلوبة'})).toBeVisible();
  await page.evaluate(()=>document.fonts.ready);await page.locator('img[src="/assets/brand.svg"]').evaluate(e=>(e as HTMLImageElement).decode());
  const geometry=await page.locator('header,aside,main h1,main h2,main form,main input,main textarea,main button,main section,main article').evaluateAll(nodes=>nodes.map(e=>{const b=e.getBoundingClientRect();return {tag:e.tagName,node:e.getAttribute('data-figma-node'),text:(e.textContent??'').trim().slice(0,80),bounds:[b.x,b.y,b.width,b.height]}}));
  fs.writeFileSync(info.outputPath('geometry.json'),JSON.stringify(geometry,null,2));
  const bounds=async(locator:ReturnType<typeof page.locator>,expected:number[])=>{const b=await locator.boundingBox();expect(b).not.toBeNull();for(const [i,v] of [b!.x,b!.y,b!.width,b!.height].entries())expect(Math.abs(v-expected[i]),JSON.stringify({actual:b,expected})).toBeLessThanOrEqual(1);};
  await bounds(page.locator('header'),[0,0,1440,88]);if(node!=='21-1240')await bounds(page.locator('aside'),[1192,88,248,936]);await bounds(page.locator('main h1'),[40,116,1100,41]);
  if(node==='21-1108'){
   for(let i=0;i<3;i++)await bounds(page.locator('main article').nth(i),[40,230+i*140,1100,120]);
   await bounds(page.getByRole('button',{name:'إرسال رسالة'}),[40,690,240,48]);
  }else if(node==='21-1194'){
   await bounds(page.getByRole('textbox',{name:'ابحث في الإشعارات'}),[240,222,900,54]);await bounds(page.getByRole('button',{name:'عرض الإشعار'}),[40,225,180,48]);await bounds(page.locator('[data-figma-node="21:1223"]'),[40,310,1100,330]);
   for(let i=0;i<3;i++)await bounds(page.locator('main section button').nth(i),[60,366+i*80,1060,68]);
  }else{
   const create=node==='21-1240',x=create?345:220,height=create?524:618;
   await bounds(page.locator('main form'),[x,225,750,height]);
   await bounds(page.getByRole('button',{name:create?'تسجيل جهة عمل':'حفظ بيانات التواصل',exact:true}),[x+30,225+height-76,690,48]);
   const fields=create?['اسم جهة العمل','رقم الهاتف','البريد المهني','المدينة']:['اسم جهة العمل','الموقع الإلكتروني (اختياري)','رقم الهاتف','البريد المهني','المدينة'];
   for(let i=0;i<fields.length;i++)await bounds(page.getByLabel(fields[i],{exact:true}),[x+30,309+i*94,690,54]);
  }
  const actual=PNG.sync.read(await page.screenshot({path:info.outputPath('actual.png'),animations:'disabled'}));
  const ref=await browser.newPage({viewport:{width:1440,height:1024},deviceScaleFactor:1});let expected:PNG;try{await ref.goto(pathToFileURL(source).href);expected=PNG.sync.read(await ref.screenshot({path:info.outputPath('reconstructed.png')}));}finally{await ref.close();}
  const diff=new PNG({width:1440,height:1024}),differing=pixelmatch(expected.data,actual.data,diff.data,1440,1024,{threshold:0,includeAA:true});
  const report={node,reference:'source-derived SVG, not native Figma export',sha256:createHash('sha256').update(bytes).digest('hex'),differing,total:1474560,matchingPercent:100*(1-differing/1474560),acceptance:'NOT_APPROVED'};
  fs.writeFileSync(info.outputPath('diff.png'),PNG.sync.write(diff));fs.writeFileSync(info.outputPath('report.json'),JSON.stringify(report,null,2));console.log(JSON.stringify(report));
 });
}

for(const node of ['14-290','14-344','14-765','14-812']){
 test('WEB-16 source-derived visual measurement '+node,async({page,browser},info)=>{
  const dir=process.env.FIGMA_SVG_DIR;test.skip(!dir,'Source-derived SVG required');
  const source=path.resolve(dir!,node+'.svg'),bytes=fs.readFileSync(source);
  const appId='12345678-1234-4234-8234-123456789b01',root='/candidate/applications/'+appId,api='**/api/v1/web/candidate/applications/'+appId;
  await page.route('**/api/v1/web/sessions/current',r=>r.fulfill({json:{sessionId:'synthetic-session',userId:'synthetic-user',accountKind:'Candidate',accessExpiresAt:'2027-01-01T00:00:00Z',expiresAt:'2027-01-01T00:00:00Z'}}));
  await page.route(api,r=>r.fulfill({json:{id:appId,jobId:id,status:node==='14-344'?'Interview':'Review',revision:1,createdAt:stamp,updatedAt:stamp}}));
  await page.route(api+'/history',r=>r.fulfill({json:[{fromStatus:null,toStatus:'Submitted',occurredAt:stamp,revision:0},{fromStatus:'Submitted',toStatus:'Review',occurredAt:stamp,revision:1}]}));
  await page.route(api+'/interviews',r=>r.fulfill({json:[{id:'12345678-1234-4234-8234-123456789b02',applicationId:appId,status:'Invited',revision:0,startsAt:'2099-12-16T07:00:00Z',durationMinutes:30,timeZone:'Asia/Aden',mode:'Remote',instructions:'راجع وصف الوظيفة وأحضر أسئلتك.',createdAt:stamp}]}));
  await page.route('**/api/v1/jobs/'+id,r=>r.fulfill({json:detail}));
  await page.goto(node==='14-290'?root:node==='14-344'?root+'/interviews':node==='14-812'?root+'/withdraw':'/jobs/'+id+'/report');
  await expect(node==='14-290'?page.getByRole('link',{name:'سحب الطلب'}):node==='14-344'?page.getByRole('button',{name:'تأكيد الموعد'}):node==='14-812'?page.getByRole('button',{name:'تأكيد السحب'}):page.getByRole('button',{name:'إرسال البلاغ'})).toBeVisible();
  await page.evaluate(()=>document.fonts.ready);await page.locator('img[src="/assets/brand.svg"]').evaluate(e=>(e as HTMLImageElement).decode());
  const geometry=await page.locator('header,aside,main h1,main h2,main form,main input,main textarea,main button,main section,main article,main a').evaluateAll(nodes=>nodes.map(e=>{const b=e.getBoundingClientRect();return {tag:e.tagName,node:e.getAttribute('data-figma-node'),text:(e.textContent??'').trim().slice(0,80),bounds:[b.x,b.y,b.width,b.height]}}));
  fs.writeFileSync(info.outputPath('geometry.json'),JSON.stringify(geometry,null,2));
  const actual=PNG.sync.read(await page.screenshot({path:info.outputPath('actual.png'),animations:'disabled'}));
  const ref=await browser.newPage({viewport:{width:1440,height:1024},deviceScaleFactor:1});let expected:PNG;try{await ref.goto(pathToFileURL(source).href);expected=PNG.sync.read(await ref.screenshot({path:info.outputPath('reconstructed.png')}));}finally{await ref.close();}
  const diff=new PNG({width:1440,height:1024}),differing=pixelmatch(expected.data,actual.data,diff.data,1440,1024,{threshold:0,includeAA:true});
  const report={node,reference:'source-derived SVG, not native Figma export',sha256:createHash('sha256').update(bytes).digest('hex'),differing,total:1474560,matchingPercent:100*(1-differing/1474560),acceptance:'NOT_APPROVED'};
  fs.writeFileSync(info.outputPath('diff.png'),PNG.sync.write(diff));fs.writeFileSync(info.outputPath('report.json'),JSON.stringify(report,null,2));console.log(JSON.stringify(report));
  const bounds=async(locator:ReturnType<typeof page.locator>,expected:number[])=>{const b=await locator.boundingBox();expect(b).not.toBeNull();for(const [i,v] of [b!.x,b!.y,b!.width,b!.height].entries())expect(Math.abs(v-expected[i]),JSON.stringify({actual:b,expected})).toBeLessThanOrEqual(1);};
  await bounds(page.locator('header'),[0,0,1440,88]);await bounds(page.locator('aside'),[1192,88,248,936]);await bounds(page.locator('main h1'),[40,116,1100,41]);
  if(node==='14-290'||node==='14-344'){const h=node==='14-290'?114:120;for(let i=0;i<3;i++)await bounds(page.locator('main article').nth(i),[40,282+i*(h+16),1100,h]);}
  else if(node==='14-765'){await bounds(page.locator('main form'),[220,222,750,520]);await bounds(page.getByRole('button',{name:'إرسال البلاغ'}),[250,670,690,48]);}
  else {await bounds(page.locator('[data-figma-node="14:843"]'),[240,230,710,470]);await bounds(page.getByRole('button',{name:'تأكيد السحب'}),[395,562,400,48]);}
 });
}

for(const node of ['14-398','14-457','14-504','14-551']){
 test('WEB-17 source-derived visual measurement '+node,async({page,browser},info)=>{
  const dir=process.env.FIGMA_SVG_DIR;test.skip(!dir,'Source-derived SVG required');
  const source=path.resolve(dir!,node+'.svg'),bytes=fs.readFileSync(source);
  const mode=node==='14-398'?'cvs':node==='14-457'?'experience':node==='14-504'?'education':'preferences';
  await page.route('**/api/v1/web/sessions/current',r=>r.fulfill({json:{sessionId:'synthetic-session',userId:'synthetic-user',accountKind:'Candidate',accessExpiresAt:'2027-01-01T00:00:00Z',expiresAt:'2027-01-01T00:00:00Z'}}));
  await page.route('**/api/v1/web/candidate/profile',r=>r.fulfill({json:{version:0,displayName:'اسم تجريبي',headline:null,summary:null,city:null,experience:[],education:[],skills:[],preferences:{remote:false,workMode:null}}}));
  await page.route('**/api/v1/web/candidate/cvs',r=>r.fulfill({json:['السيرة الذاتية — أمثلة.pdf','سيرة تقنية.pdf','مستند تعريفي.pdf'].map((name,i)=>({id:'12345678-1234-4234-8234-'+String(i+1).padStart(12,'0'),name,sizeBytes:[430080,317440,153600][i],status:'Clean',createdAt:'2026-12-0'+(7-i)+'T00:00:00Z'}))}));
  await page.goto('/candidate/profile/'+mode);
  await expect(mode==='cvs'?page.getByRole('button',{name:/سيرة تقنية.pdf/}):page.getByRole('heading',{name:'البيانات المطلوبة'})).toBeVisible();
  await page.evaluate(()=>document.fonts.ready);await page.locator('img[src="/assets/brand.svg"]').evaluate(e=>(e as HTMLImageElement).decode());
  const geometry=await page.locator('header,aside,main h1,main h2,main form,main input,main textarea,main select,main button,main section,main a').evaluateAll(nodes=>nodes.map(e=>{const b=e.getBoundingClientRect();return {tag:e.tagName,node:e.getAttribute('data-figma-node'),text:(e.textContent??'').trim().slice(0,80),bounds:[b.x,b.y,b.width,b.height]}}));
  fs.writeFileSync(info.outputPath('geometry.json'),JSON.stringify(geometry,null,2));
  const actual=PNG.sync.read(await page.screenshot({path:info.outputPath('actual.png'),animations:'disabled'}));
  const ref=await browser.newPage({viewport:{width:1440,height:1024},deviceScaleFactor:1});let expected:PNG;try{await ref.goto(pathToFileURL(source).href);expected=PNG.sync.read(await ref.screenshot({path:info.outputPath('reconstructed.png')}));}finally{await ref.close();}
  const diff=new PNG({width:1440,height:1024}),differing=pixelmatch(expected.data,actual.data,diff.data,1440,1024,{threshold:0,includeAA:true});
  const report={node,reference:'source-derived SVG, not native Figma export',sha256:createHash('sha256').update(bytes).digest('hex'),differing,total:1474560,matchingPercent:100*(1-differing/1474560),acceptance:'NOT_APPROVED'};
  fs.writeFileSync(info.outputPath('diff.png'),PNG.sync.write(diff));fs.writeFileSync(info.outputPath('report.json'),JSON.stringify(report,null,2));console.log(JSON.stringify(report));
  const bounds=async(locator:ReturnType<typeof page.locator>,expected:number[])=>{const b=await locator.boundingBox();expect(b).not.toBeNull();for(const [i,v] of [b!.x,b!.y,b!.width,b!.height].entries())expect(Math.abs(v-expected[i]),JSON.stringify({actual:b,expected})).toBeLessThanOrEqual(1);};
  await bounds(page.locator('header'),[0,0,1440,88]);await bounds(page.locator('aside'),[1192,88,248,936]);await bounds(page.locator('main h1'),[40,116,1100,41]);
  if(mode==='cvs'){await bounds(page.getByLabel('رفع سيرة ذاتية'),[240,219,900,54]);await bounds(page.getByRole('button',{name:'رفع ملف'}),[40,222,180,48]);await bounds(page.locator('[data-figma-node="14:439"]'),[40,350,1100,310]);for(let i=0;i<3;i++)await bounds(page.locator('main section button').nth(i),[60,404+i*78,1060,68]);}
  else {await bounds(page.locator('main form'),[220,222,750,520]);await bounds(page.getByRole('button',{name:mode==='experience'?'حفظ الخبرة':mode==='education'?'حفظ المؤهل':'حفظ التفضيلات'}),[250,670,690,48]);}
 });
}
