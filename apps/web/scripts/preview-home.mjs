import { chromium } from 'playwright';
import { PNG } from 'pngjs';
import pixelmatch from 'pixelmatch';
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
const dir='test-results/home-qualification';mkdirSync(dir,{recursive:true});
const expected=PNG.sync.read(readFileSync('/root/alrabee-web-design-analysis/reference/home-1440x1024.png'));
const browser=await chromium.launch();
try {
 const p=await browser.newPage({viewport:{width:1440,height:1024},deviceScaleFactor:1});
 await p.goto('http://127.0.0.1:6021/iframe.html?id=qualification-web-01--figma-fixture&viewMode=story');
 const home=p.locator('[data-figma-node="1:15"]');await home.waitFor();await p.evaluate(()=>document.fonts.ready);
 await p.locator('img[src="/assets/brand.svg"]').evaluate(img=>img.decode());
 const actual=PNG.sync.read(await p.screenshot({path:dir+'/actual.png'}));
 const diff=new PNG({width:1440,height:1024});
 const different=pixelmatch(expected.data,actual.data,diff.data,1440,1024,{threshold:0,includeAA:true});
 writeFileSync(dir+'/diff.png',PNG.sync.write(diff));
 const bounds=await home.locator('[data-figma-node]').evaluateAll(els=>els.map(e=>{let b=e.getBoundingClientRect();return {id:e.getAttribute('data-figma-node'),x:b.x,y:b.y,width:b.width,height:b.height}}));
 const checks=[];
 for(const width of [320,390,768,1440]){await p.setViewportSize({width,height:1024});const fit=await p.evaluate(()=>document.documentElement.scrollWidth<=innerWidth);checks.push({width,fit});}
 console.log(JSON.stringify({different,total:1440*1024,matchingPercent:(100*(1-different/(1440*1024))).toFixed(4),bounds,checks},null,2));
 if(checks.some(x=>!x.fit))process.exitCode=1;
}finally{await browser.close();}
