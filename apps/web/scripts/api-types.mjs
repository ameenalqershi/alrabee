// Generates typed API paths from the OpenAPI contract. The X-CSRF-TOKEN header
// is injected by the client middleware (lib/api/client.ts), so it is made
// optional in the generated types instead of being threaded through every call.
import { execFileSync } from 'node:child_process';
import { readFileSync, writeFileSync } from 'node:fs';
const out = 'lib/api/schema.d.ts';
execFileSync('npx', ['openapi-typescript', '../../contracts/openapi/v1.json', '-o', out], { stdio: 'inherit' });
const src = readFileSync(out, 'utf8').replace(/header: \{\n(\s+)"X-CSRF-TOKEN": string;\n(\s+)\};/g, 'header?: {\n$1"X-CSRF-TOKEN"?: string;\n$2};')
  .replace(/"X-CSRF-TOKEN": string;/g, '"X-CSRF-TOKEN"?: string;');
writeFileSync(out, src);
