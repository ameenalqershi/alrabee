import {test,expect} from '@playwright/test';
import {PNG} from 'pngjs';
import pixelmatch from 'pixelmatch';
import fs from 'node:fs';
import {createHash} from 'node:crypto';

test('record strict home comparison against original Figma export',async({page},info)=>{
 const source=process.env.FIGMA_HOME_REFERENCE;
 test.skip(!source,'Original Figma PNG must be supplied; never use a generated substitute');
 const stamp='2026-01-01T00:00:00Z';
 const jobs=[
 {id:'11111111-1111-4111-8111-111111111111',title:'مصمم تجربة مستخدم',city:'',workMode:'Remote',employmentType:'PartTime'},
 {id:'22222222-2222-4222-8222-222222222222',title:'محاسب مالي',city:'عدن',workMode:null,employmentType:'FullTime'},
 {id:'33333333-3333-4333-8333-333333333333',title:'مطوّر برمجيات',city:'صنعاء',workMode:null,employmentType:'FullTime'}
 ].map(j=>({...j,publishedAt:stamp,expiresAt:null,category:null,minimumExperienceYears:null}));
 await page.route('**/api/v1/jobs?*',r=>r.fulfill({json:{items:jobs,next:null}}));
 await page.goto('/');await expect(page.getByRole('heading',{name:'مطوّر برمجيات'})).toBeVisible();
 await page.evaluate(()=>document.fonts.ready);await page.locator('img[src="/assets/brand.svg"]').evaluate(img=>(img as HTMLImageElement).decode());
 const bytes=fs.readFileSync(source!);const expected=PNG.sync.read(bytes);
 const actual=PNG.sync.read(await page.screenshot({path:info.outputPath('actual.png'),animations:'disabled'}));
 expect([actual.width,actual.height]).toEqual([expected.width,expected.height]);
 const diff=new PNG({width:actual.width,height:actual.height});
 const differing=pixelmatch(expected.data,actual.data,diff.data,actual.width,actual.height,{threshold:0,includeAA:true});
 const result={node:'1:15',referenceSha256:createHash('sha256').update(bytes).digest('hex'),differing,total:actual.width*actual.height,matchingPercent:(1-differing/(actual.width*actual.height))*100,acceptance:'NOT_APPROVED',note:'Actual route with confidential identity and explicit WorkMode semantics; no threshold waiver.'};
 fs.writeFileSync(info.outputPath('diff.png'),PNG.sync.write(diff));fs.writeFileSync(info.outputPath('report.json'),JSON.stringify(result,null,2));console.log(JSON.stringify(result));
});
