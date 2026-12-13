import fs from 'node:fs';
import path from 'node:path';
import {fileURLToPath} from 'node:url';
import {Resvg} from '@resvg/resvg-js';
import {PNG} from 'pngjs';
const root=path.resolve(path.dirname(fileURLToPath(import.meta.url)),'../..');
const ref=process.argv[2];
if(!ref) throw Error('Pass reconstructed SVG directory');
const manifest=JSON.parse(fs.readFileSync(root+'/design/export-manifest.json')).manifest;
const results=[];
const white=(data,i,c)=>Math.round(data[i+c]*data[i+3]/255+255-data[i+3]);
for(const s of manifest){
 const role=s.role==='shared'?'candidate':s.role;
 const file=root+'/'+role+'/build/design-evidence/'+s.number+'.png';
 const reference=path.join(ref,s.id.replace(':','-')+'.svg');
 if(!fs.existsSync(file))throw Error('Missing capture '+file);
 const a=PNG.sync.read(new Resvg(fs.readFileSync(reference),{fitTo:{mode:'original'}}).render().asPng()), b=PNG.sync.read(fs.readFileSync(file));
 if(a.width!==390||a.height!==844||b.width!==390||b.height!==844)throw Error('Wrong viewport '+s.id);
 let total=0,changed=0;
 for(let i=0;i<a.data.length;i+=4){
  let max=0;
  for(let c=0;c<3;c++){const d=Math.abs(white(a.data,i,c)-white(b.data,i,c));total+=d;max=Math.max(max,d);}
  if(max>24)changed++;
 }
 const pixels=a.width*a.height;
 results.push({id:s.id,role:s.role,screen:s.number,title:s.title,meanAbsoluteRgbError:+(total/(pixels*3)).toFixed(3),changedPixelsPct:+(100*changed/pixels).toFixed(3)});
}
const report={status:'diagnostic only; reference reconstructed from original Figma geometry, not calibrated or independently approved',viewport:'390x844',changedPixelDefinition:'maximum absolute RGB channel difference >24 after compositing over white',screens:results.length,meanAbsoluteRgbError:+(results.reduce((a,r)=>a+r.meanAbsoluteRgbError,0)/results.length).toFixed(3),meanChangedPixelsPct:+(results.reduce((a,r)=>a+r.changedPixelsPct,0)/results.length).toFixed(3),results};
fs.writeFileSync(root+'/design/visual-diagnostics.json',JSON.stringify(report,null,2)+'\n');
console.log(JSON.stringify({screens:report.screens,meanAbsoluteRgbError:report.meanAbsoluteRgbError,meanChangedPixelsPct:report.meanChangedPixelsPct,worst:results.toSorted((a,b)=>b.changedPixelsPct-a.changedPixelsPct).slice(0,5)},null,2));
