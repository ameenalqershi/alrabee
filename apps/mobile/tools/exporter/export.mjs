import fs from 'node:fs';
import path from 'node:path';
import {fileURLToPath} from 'node:url';
import {flutterMain} from '../FigmaToCode/packages/backend/src/flutter/flutterMain';
import {defaultPluginSettings} from '../FigmaToCode/packages/types/src/defaultSettings';
const root=path.resolve(path.dirname(fileURLToPath(import.meta.url)), '../..'), m=JSON.parse(fs.readFileSync(root+'/design/decoded.json','utf8')), nodes=m.nodeChanges;
const id=g=>g.sessionID+':'+g.localID, by=new Map(nodes.map(n=>[id(n.guid),n])), children=new Map();
for(const n of nodes)if(n.parentIndex){const k=id(n.parentIndex.guid);if(!children.has(k))children.set(k,[]);children.get(k).push(n);}
for(const v of children.values())v.sort((a,b)=>a.parentIndex.position<b.parentIndex.position?-1:a.parentIndex.position>b.parentIndex.position?1:0);
const pathCache=new Map(), warnings=[], manifest=[];
function commands(index){if(pathCache.has(index))return pathCache.get(index);const b=Buffer.from(m.blobs[index].bytes,'hex');let pos=0,p=[];while(pos<b.length){const op=b[pos++],count=[0,2,2,4,6][op];if(count===undefined||pos+count*4>b.length)throw Error('bad path '+index);let v=[];for(let k=0;k<count;k++){v.push(+b.readFloatLE(pos).toFixed(7));pos+=4;}if(op!==0||p.length)p.push(['Z','M','L','Q','C'][op]+(v.length?' '+v.join(' '):''));}const out=p.join(' ');pathCache.set(index,out);return out;}
function handles(t){const det=t.m00*t.m11-t.m01*t.m10;return [[0,0.5],[1,0.5],[0,1]].map(([x,y])=>({x:(t.m11*(x-t.m02)-t.m01*(y-t.m12))/det,y:(-t.m10*(x-t.m02)+t.m00*(y-t.m12))/det}));}
const paints=a=>(a||[]).filter(p=>p.visible!==false).map(p=>({...p,opacity:(p.opacity??1)*(p.type==='SOLID'?(p.color?.a??1):1),...(p.type==='GRADIENT_LINEAR'?{gradientStops:p.stops,gradientHandlePositions:handles(p.transform),gradientTransform:[[p.transform.m00,p.transform.m01,p.transform.m02],[p.transform.m10,p.transform.m11,p.transform.m12]]}:{})}));
const geom=a=>(a||[]).map(p=>({windingRule:p.windingRule,data:commands(p.commandsBlob)})).filter(p=>p.data.startsWith('M '));
function normalize(n,parent,owner,derived,prefix='',depth=0){if(depth>40)throw Error('cycle');const data={...n,...derived}, k=id(n.guid), name=n.name||n.type, t=data.transform||{}, size=data.size||{x:0,y:0}, type=({ROUNDED_RECTANGLE:'RECTANGLE',SYMBOL:'COMPONENT'})[n.type]||n.type;
const out={id:prefix+k,uniqueName:'Layer'+(prefix+k).replace(/[^a-zA-Z0-9]/g,'_'),name,type,visible:n.visible!==false,width:size.x,height:size.y,x:parent?(t.m02||0):0,y:parent?(t.m12||0):0,rotation:-Math.atan2(t.m10||0,t.m00??1)*180/Math.PI,opacity:n.opacity??1,blendMode:'NORMAL',effects:n.effects||[],fills:paints(n.fillPaints),strokes:paints(n.strokePaints),strokeWeight:n.strokeWeight??0,strokeAlign:n.strokeAlign??'INSIDE',strokeJoin:n.strokeJoin,strokeCap:n.strokeCap,cornerRadius:n.cornerRadius??0,layoutMode:'NONE',layoutGrow:0,layoutSizingHorizontal:'FIXED',layoutSizingVertical:'FIXED',layoutPositioning:'ABSOLUTE',primaryAxisAlignItems:'MIN',counterAxisAlignItems:'MIN',primaryAxisSizingMode:'FIXED',counterAxisSizingMode:'FIXED',constraints:{horizontal:'MIN',vertical:'MIN'},clipsContent:n.frameMaskDisabled===false,absoluteBoundingBox:{x:(parent?.absoluteBoundingBox.x||0)+(parent?(t.m02||0):0),y:(parent?.absoluteBoundingBox.y||0)+(parent?(t.m12||0):0),width:size.x,height:size.y},parent};
if(type==='TEXT'){let chars=n.textData?.characters||'';for(const r of n.componentPropRefs||[]){if(r.componentPropNodeField==='TEXT_DATA'){const a=owner?.componentPropAssignments?.find(a=>id(a.defID)===id(r.defID));if(a?.value?.textValue)chars=a.value.textValue.characters;}}
const fontSize=n.fontSize||14, fontName=n.fontName||{family:'Tajawal',style:'Medium'}, fontWeight=fontName.style==='Bold'?700:400;
const unit=v=>v?{value:v.units==='RAW'?v.value*100:v.value,unit:['PERCENT','RAW'].includes(v.units)?'PERCENT':'PIXELS'}:{unit:'AUTO'};
Object.assign(out,{characters:chars,fontName,fontWeight,fontSize,textAlignHorizontal:n.textAlignHorizontal||'LEFT',textAlignVertical:n.textAlignVertical||'TOP',textAutoResize:'NONE',letterSpacing:unit(n.letterSpacing),lineHeight:unit(n.lineHeight),styledTextSegments:[{characters:chars,start:0,end:chars.length,fontSize,fontName,fontWeight,letterSpacing:unit(n.letterSpacing),lineHeight:unit(n.lineHeight),textCase:'ORIGINAL',textDecoration:'NONE',fills:out.fills,openTypeFeatures:{},uniqueId:k}]});}
if(type==='VECTOR'){let g=geom(n.fillGeometry);if(!out.fills.length||!g.length){g=geom(n.strokeGeometry);out.fills=out.strokes;out.strokes=[];out.strokeWeight=0;}else if(out.strokes.length){warnings.push('combined vector stroke approximation '+k);}out.vectorPaths=g;}
if(['FRAME','COMPONENT','INSTANCE','GROUP'].includes(type)){
let next=children.get(k)||[], active=owner, pre=prefix;
if(type==='INSTANCE'){const master=by.get(id(n.symbolData.symbolID));if(!master)throw Error('missing master '+k);next=children.get(id(master.guid))||[];active=n;pre=prefix+k+'/';}
out.children=next.map(c=>{const ov=type==='INSTANCE'?n.derivedSymbolData?.find(x=>x.guidPath.guids.length===1&&id(x.guidPath.guids[0])===id(c.guid)):undefined;return normalize(c,out,active,ov,pre,depth+1);});}
return out;}
const boards = {'1:455':'candidate','14:853':'candidate','14:4060':'admin','14:5438':'shared','21:1268':'employer','21:2356':'admin'};
const screens=nodes.filter(n=>n.type==='FRAME'&&n.parentIndex&&boards[id(n.parentIndex.guid)]&&n.visible!==false);
for(const n of screens){
 const role=boards[id(n.parentIndex.guid)], [number,title]=n.name.split(' / '), key=role+'_'+number.toLowerCase(), cls='Alrabee'+role[0].toUpperCase()+role.slice(1)+'Screen'+number, dir=root+'/packages/alrabee_design/lib/generated';
 fs.mkdirSync(dir,{recursive:true});
 try{const node=normalize(n);node.name=cls;const warn=[];const result=flutterMain([node],{...defaultPluginSettings,framework:'Flutter',flutterGenerationMode:'stateless',useColorVariables:false},[],undefined,w=>warn.push(w));let code=result.code.replaceAll("package:material_ui/material_ui.dart","package:flutter/material.dart");code=code.replaceAll('fontFamily: "Tajawal",','fontFamily: "Tajawal", package: "alrabee_design",').replaceAll("fontFamily: 'Tajawal',","fontFamily: 'Tajawal', package: 'alrabee_design',");const found=code.match(/class (\w+) extends StatelessWidget/);if(!found)throw Error('missing widget');code=code.replace('class '+found[1]+' extends','class '+cls+' extends');const file=key+'.dart';fs.writeFileSync(dir+'/'+file,'// Generated by FigmaToCode from '+id(n.guid)+' '+n.name+'\n'+code+'\n');manifest.push({role,number,title,id:id(n.guid),file,cls,warnings:warn});}catch(e){manifest.push({role,number,title,id:id(n.guid),error:String(e.stack)});}
}
fs.writeFileSync(root+'/design/export-manifest.json',JSON.stringify({screens:screens.length,generated:manifest.filter(x=>!x.error).length,errors:manifest.filter(x=>x.error),warnings,manifest},null,2));console.log(JSON.stringify({screens:screens.length,generated:manifest.filter(x=>!x.error).length,errors:manifest.filter(x=>x.error).slice(0,8),generatorWarnings:manifest.reduce((s,x)=>s+(x.warnings?.length||0),0),adapterWarnings:warnings.length},null,2));

for (const role of ['candidate','employer','admin']) {
 const items=manifest.filter(s=>!s.error&&(s.role===role||s.role==='shared'));
 const imports=items.map(s=>"import 'generated/"+s.file+"';").join('\n');
 const entries=items.map(s=>'  DesignScreen('+JSON.stringify(s.number)+', '+JSON.stringify(s.title)+', () => '+s.cls+'()),').join('\n');
 fs.writeFileSync(root+'/packages/alrabee_design/lib/'+role+'.dart',"import 'catalog.dart';\n"+imports+"\n\nfinal "+role+"Screens = <DesignScreen>[\n"+entries+"\n];\n");
}
if (screens.length!==85 || manifest.some(s=>s.error)) process.exitCode=1;
