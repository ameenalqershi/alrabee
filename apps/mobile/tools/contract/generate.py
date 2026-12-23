"""Generate the native operation registry from the repository's canonical OpenAPI."""
import json, hashlib, pathlib
root=pathlib.Path(__file__).resolve().parents[2]
source=root.parent.parent/'contracts/openapi/v1.json'
raw=source.read_bytes(); spec=json.loads(raw)
out=root/'packages/alrabee_design/lib/integration/operations.g.dart'
lines=["// GENERATED from contracts/openapi/v1.json; SHA-256 "+hashlib.sha256(raw).hexdigest(),
"part of 'api.dart';","const operations = <String, Operation>{"]
for path, methods in sorted(spec['paths'].items()):
 if '/web/' in path or '/web'==path[-4:]: continue
 for method, op in sorted(methods.items()):
  if method not in ('get','post','put','patch','delete'): continue
  security=op.get('security',spec.get('security',[]))
  schemes=[k for v in security for k in v]
  if any(k not in ('publicBearer','staffBearer') for k in schemes): continue
  scope='staff' if 'staffBearer' in schemes else 'public' if 'publicBearer' in schemes else 'anonymous'
  # Explicit role fence for native public operations; common public endpoints remain shared.
  role='candidate' if '/candidate/' in path else 'employer' if '/employer/' in path else 'any'
  statuses=[int(k) for k in op['responses'] if k.isdigit() and 200<=int(k)<300]
  params=op.get('parameters',[])
  query=[p['name'] for p in params if p['in']=='query']; headers=[p['name'] for p in params if p['in']=='header' and p.get('required')]
  body=op.get('requestBody',{}).get('content',{}); body_kind='json' if 'application/json' in body else 'pdf' if 'application/pdf' in body else 'none'
  def j(v):return json.dumps(v,ensure_ascii=False)
  lines.append(f"  {j(op['operationId'])}: Operation({j(method.upper())}, {j(path)}, {j(scope)}, {j(role)}, {statuses}, {j(query)}, {j(headers)}, {j(body_kind)}),")
lines.append('};');out.write_text('\n'.join(lines)+'\n')
print('Native operations:',len(lines)-4)
