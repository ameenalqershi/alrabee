import assert from 'node:assert/strict';
import {deflateRawSync,zstdCompressSync} from 'node:zlib';
import {parseSchema,encodeBinarySchema,compileSchema} from 'kiwi-schema';
import {decode} from './decode-fig.mjs';
const schema=parseSchema('message Message { string title = 1; uint count = 2; }');
const head=Buffer.alloc(12);head.write('fig-kiwi');head.writeUInt32LE(106,8);
const chunk=b=>{const h=Buffer.alloc(4);h.writeUInt32LE(b.length);return Buffer.concat([h,b]);};
const source={title:'الربيع',count:7349};
for(const compress of [zstdCompressSync,deflateRawSync]){
 const file=Buffer.concat([head,chunk(deflateRawSync(encodeBinarySchema(schema))),chunk(compress(compileSchema(schema).encodeMessage(source)))]);
 assert.deepEqual(decode(file).message,source);
 assert.throws(()=>decode(file.subarray(0,-1)),/Truncated/);
}
console.log('PASS: both compression variants, Arabic text, schema decoding, truncated-file rejection');
