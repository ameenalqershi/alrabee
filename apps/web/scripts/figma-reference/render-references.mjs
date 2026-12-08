import fs from 'node:fs';
import {createHash} from 'node:crypto';
import path from 'node:path';
const input=process.argv[2]??'decoded.json',out=process.argv[3]??'svg-references';
const m=JSON.parse(fs.readFileSync(input)),nodes=m.nodeChanges,id=g=>g.sessionID+':'+g.localID,by=new Map(nodes.map(n=>[id(n.guid),n])),children=new Map();
for(const n of nodes)if(n.parentIndex){const k=id(n.parentIndex.guid);if(!children.has(k))children.set(k,[]);children.get(k).push(n);}
for(const v of children.values())v.sort((a,b)=>a.parentIndex.position<b.parentIndex.position?-1:a.parentIndex.position>b.parentIndex.position?1:0);
const sha=b=>createHash('sha256').update(b).digest('hex'),escape=s=>String(s).replaceAll('&','&amp;').replaceAll('<','&lt;').replaceAll('"','&quot;');
const f=n=>{if(!Number.isFinite(n))throw Error('Nonfinite geometry');return +n.toFixed(7);};
const cache=new Map();
function commands(index){
 if(cache.has(index))return cache.get(index);
 const b=Buffer.from(m.blobs[index].bytes,'hex');let pos=0,parts=[];
 while(pos<b.length){const op=b[pos++],count=[0,2,2,4,6][op];if(count===undefined||pos+count*4>b.length)throw Error('Unsupported path opcode '+op+' blob '+index);
 const values=[];for(let k=0;k<count;k++){values.push(f(b.readFloatLE(pos)));pos+=4;}
 if(op!==0||parts.length)parts.push(['Z','M','L','Q','C'][op]+values.join(' '));}
 const d=parts.join(' ');cache.set(index,d);return d;
}
function paint(p){if(p.type!=='SOLID'||!p.color)throw Error('Unsupported paint '+p.type);let c=p.color;return 'fill="#'+['r','g','b'].map(k=>Math.round(c[k]*255).toString(16).padStart(2,'0')).join('')+'" fill-opacity="'+f((c.a??1)*(p.opacity??1))+'"';}
function geometry(n,key,paints){const active=(paints??[]).filter(p=>p.visible!==false);if(!active.length)return '';const g=n[key];if(!g?.length)throw Error('Missing geometry '+id(n.guid)+' '+key);return active.map(p=>g.map(x=>'<path d="'+commands(x.commandsBlob)+'" '+paint(p)+' fill-rule="'+(x.windingRule==='EVENODD'?'evenodd':'nonzero')+'"/>').join('')).join('');}
function matrix(t){return t?'matrix('+[t.m00,t.m10,t.m01,t.m11,t.m02,t.m12].map(f).join(' ')+')':'';}
let seq=0;
function render(n,root=false,owner=null,derived=null,manifest=[]){
 if(n.visible===false)return '';
 const k=id(n.guid),data={...n,...(derived??{})},t=root?null:data.transform,s=data.size;
 const record={id:k,instance:owner?id(owner.guid):null,type:n.type,name:n.name,transform:t,size:s,fillPaints:n.fillPaints,strokePaints:n.strokePaints,cornerRadius:n.cornerRadius,fontName:n.fontName,fontSize:n.fontSize,textAlignHorizontal:n.textAlignHorizontal,textAlignVertical:n.textAlignVertical,lineHeight:n.lineHeight,position:n.parentIndex?.position};
 let body='';
 if(n.type==='TEXT'){
  let chars=n.textData?.characters??'',dd=data.derivedTextData;
  for(const r of n.componentPropRefs??[]){if(r.componentPropNodeField!=='TEXT_DATA')continue;const a=owner?.componentPropAssignments?.find(a=>id(a.defID)===id(r.defID));if(a){const next=a.value.textValue.characters;if(next!==chars&&!derived?.derivedTextData)throw Error('Missing override glyphs '+k);chars=next;}}
  record.text=chars;record.glyphCount=dd?.glyphs?.length??0;
  const p=(n.fillPaints??[]).find(p=>p.visible!==false);
  if(chars&&!dd?.glyphs)throw Error('Missing glyph data '+k);
  if(p)body=(dd?.glyphs??[]).map(g=>{const d=commands(g.commandsBlob);return d?'<path d="'+d+'" transform="translate('+f(g.position.x)+' '+f(g.position.y)+') rotate('+f(g.rotation??0)+') scale('+f(g.fontSize)+' '+f(-g.fontSize)+')" '+paint(p)+'/>':'';}).join('');
 }else{
  if(!['FRAME','ROUNDED_RECTANGLE','VECTOR','INSTANCE','SYMBOL'].includes(n.type))throw Error('Unsupported node '+n.type);
  if(n.effects?.length)throw Error('Unsupported effects '+k);
  body=geometry(n,'fillGeometry',n.fillPaints);
  if(n.type==='INSTANCE'){
   const master=by.get(id(n.symbolData.symbolID));if(!master)throw Error('Missing master '+k);
   record.master=id(master.guid);record.overrides=n.componentPropAssignments?.map(a=>({id:id(a.defID),value:a.value.textValue?.characters}));
   record.symbolOverrides=n.symbolData.symbolOverrides;
   for(const child of children.get(id(master.guid))??[]){const d=n.derivedSymbolData?.find(x=>x.guidPath.guids.length===1&&id(x.guidPath.guids[0])===id(child.guid));body+=render(child,false,n,d,manifest);}
  }else for(const child of children.get(k)??[])body+=render(child,false,owner,null,manifest);
  body+=geometry(n,'strokeGeometry',n.strokePaints);
 }
 manifest.push(record);
 const transform=t?' transform="'+matrix(t)+'"':'';
 const clip=n.frameMaskDisabled===false&&s&&['FRAME','SYMBOL','INSTANCE'].includes(n.type)?'clip'+(++seq):null;
 return '<g data-node="'+k+'"'+transform+' opacity="'+f(n.opacity??1)+'">'+(clip?'<clipPath id="'+clip+'"><rect width="'+f(s.x)+'" height="'+f(s.y)+'" rx="'+f(n.cornerRadius??0)+'"/></clipPath><g clip-path="url(#'+clip+')">'+body+'</g>':body)+'</g>';
}
fs.mkdirSync(out,{recursive:true});
const inventory=JSON.parse(fs.readFileSync('inventory.json'));
const groups=inventory.groups.filter(g=>g.name.includes('WEB')&&!g.name.includes('Admin'));
const screens=groups.flatMap(g=>g.screens);
if(screens.length!==46)throw Error('Unexpected web scope '+screens.length);
const report=[];
for(const item of [...screens,...nodes.filter(n=>n.type==='SYMBOL').map(n=>({id:id(n.guid),name:n.name,size:n.size}))]){
 const n=by.get(item.id),records=[];seq=0;
 const body=render(n,true,null,null,records);
 const svg='<svg xmlns="http://www.w3.org/2000/svg" width="'+n.size.x+'" height="'+n.size.y+'" viewBox="0 0 '+n.size.x+' '+n.size.y+'"><title>'+escape(n.name)+'</title>'+body+'</svg>';
 const stem=item.id.replace(':','-');
 fs.writeFileSync(path.join(out,stem+'.svg'),svg);
 fs.writeFileSync(path.join(out,stem+'.layers.json'),JSON.stringify(records,null,2));
 report.push({id:item.id,name:item.name,size:item.size,layers:records.length,instances:records.filter(r=>r.master).length,glyphs:records.reduce((a,r)=>a+(r.glyphCount??0),0),sha256:sha(svg)});
}
fs.writeFileSync(path.join(out,'manifest.json'),JSON.stringify({sourceSha256:sha(fs.readFileSync(input)),status:'reconstructed-reference-pending-calibration',screens:screens.length,components:6,report},null,2));
console.log(JSON.stringify({screens:screens.length,components:6,layers:report.reduce((a,r)=>a+r.layers,0),glyphs:report.reduce((a,r)=>a+r.glyphs,0),paths:cache.size}));
