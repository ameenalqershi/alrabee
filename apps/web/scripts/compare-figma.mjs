import { chromium } from 'playwright';
import { PNG } from 'pngjs';
import pixelmatch from 'pixelmatch';
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';
import { createHash } from 'node:crypto';
const reference=process.env.FIGMA_REFERENCE_DIR;
if(!reference) throw Error('Set FIGMA_REFERENCE_DIR to original Figma PNG exports');
const grayscale=process.argv.includes('--grayscale');
const output=resolve(grayscale?'test-results/figma-grayscale':'test-results/figma');mkdirSync(output,{recursive:true});
const browser=await chromium.launch({args:grayscale?['--disable-lcd-text']:[]});
const page=await browser.newPage({viewport:{width:1440,height:1024},deviceScaleFactor:1});
const entries=[
 ['primary','[data-figma-component="1:2"]','primary-1-2.png'],['accent','[data-figma-component="1:4"]','accent-1-4.png'],
 ['input-default','[data-figma-component="1:6"]','input-1-6.png'],['card','[data-figma-component="1:8"]','job-1-8.png'], ['record','[data-figma-component="14:167"]','record-14-167.png'], ['row','[data-figma-component="14:171"]','row-14-171.png']
];
const report=[];
try{
 for(const [story,selector,file] of entries){
  await page.goto('http://127.0.0.1:'+(process.env.STORYBOOK_PORT ?? 6006)+'/iframe.html?id=alrabee-primitives--'+story+'&viewMode=story');
  await page.locator(selector).waitFor();await page.evaluate(()=>document.fonts.ready);
  const source=readFileSync(resolve(reference,file));
  const sourceSha256=createHash('sha256').update(source).digest('hex');
  const expected=PNG.sync.read(source);
  // Figma isolated component exports have an opaque #e5e5e5 canvas. Normalize only the test canvas, not the product UI.
  await page.addStyleTag({content:'html, body { background: #e5e5e5 !important; }'});
  const actual=PNG.sync.read(await page.locator(selector).screenshot({path:resolve(output,story+'-actual.png')}));
  if(expected.width!==actual.width||expected.height!==actual.height) {report.push({story,referenceSize:[expected.width,expected.height],actualSize:[actual.width,actual.height],sourceSha256,status:'geometry-mismatch'});continue;}
  for(let i=0;i<expected.data.length;i+=4){
   const a=expected.data[i+3]/255;
   for(let c=0;c<3;c++)expected.data[i+c]=Math.round(expected.data[i+c]*a+[229,229,229][c]*(1-a));
   expected.data[i+3]=255;
  }
  const diff=new PNG({width:actual.width,height:actual.height});
  const different=pixelmatch(expected.data,actual.data,diff.data,actual.width,actual.height,{threshold:0,includeAA:true});
  writeFileSync(resolve(output,story+'-diff.png'),PNG.sync.write(diff));
  const diagnosticDifferent=pixelmatch(expected.data,actual.data,null,actual.width,actual.height,{threshold:0.1,includeAA:false});
  report.push({story,sourceSha256,renderer:grayscale?'grayscale':'default',diagnosticDifferent,width:actual.width,height:actual.height,different,total:actual.width*actual.height,matchingPercent:((1-different/(actual.width*actual.height))*100).toFixed(4)});
 }
}finally{await browser.close();}
writeFileSync(resolve(output,'report.json'),JSON.stringify(report,null,2));console.log(JSON.stringify(report,null,2));
if(process.argv.includes('--require-exact')&&report.some(r=>r.different!==0))process.exitCode=1;
