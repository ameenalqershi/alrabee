import fs from 'node:fs';
import {execFileSync} from 'node:child_process';
import {inflateRawSync,zstdDecompressSync} from 'node:zlib';
import {createHash} from 'node:crypto';
import {decodeBinarySchema,compileSchema} from 'kiwi-schema';
export function decode(b) {
  if (b.subarray(0,8).toString() !== 'fig-kiwi') throw Error('Unsupported signature');
  const version=b.readUInt32LE(8); let pos=12;
  function chunk(){const n=b.readUInt32LE(pos);pos+=4;if(pos+n>b.length)throw Error('Truncated chunk');const c=b.subarray(pos,pos+n);pos+=n;return c;}
  const schema=decodeBinarySchema(inflateRawSync(chunk()));
  const c=chunk();
  const raw=c.readUInt32LE(0)===0xfd2fb528?zstdDecompressSync(c):inflateRawSync(c);
  if(pos!==b.length) throw Error('Unexpected trailing bytes');
  const message=compileSchema(schema).decodeMessage(raw);
  return {version,schemaCount:schema.definitions.length,bytes:raw.length,message};
}
if(process.argv[2]){
  const file=process.argv[2], b=file.endsWith('.zip')?execFileSync('unzip',['-p',file,'canvas.fig'],{maxBuffer:64*1024*1024}):fs.readFileSync(file);
  const d=decode(b), nodes=d.message.nodeChanges;
  const byType={}; for(const n of nodes)byType[n.type]=(byType[n.type]??0)+1;
  const id=g=>g.sessionID+':'+g.localID;
  const children=new Map();for(const n of nodes){if(n.parentIndex){const k=id(n.parentIndex.guid);if(!children.has(k))children.set(k,[]);children.get(k).push(n);}}
  const groups=(children.get('0:1')??[]).filter(n=>n.type==='FRAME'&&n.visible&&/WEB|MOBILE/.test(n.name)).map(n=>({id:id(n.guid),name:n.name,screens:(children.get(id(n.guid))??[]).filter(c=>c.type==='FRAME'&&c.visible).map(c=>({id:id(c.guid),name:c.name,size:c.size}))}));
  const out={sha256:createHash('sha256').update(b).digest('hex'),version:d.version,schemaCount:d.schemaCount,bytes:d.bytes,byType,groups,blobs:d.message.blobs.length};
  fs.writeFileSync('inventory.json',JSON.stringify(out,null,2));fs.writeFileSync('decoded.json',JSON.stringify(d.message,(_,v)=>typeof v==='bigint'?v.toString():v instanceof Uint8Array?Buffer.from(v).toString('hex'):v)); console.log(JSON.stringify({...out,groups:groups.map(g=>({name:g.name,count:g.screens.length}))},null,2));
}
