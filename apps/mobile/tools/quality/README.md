# MOB-14 mobile qualification

Independent gate, stacked on `feature/MOB-00` at `2883b59` to preserve unpushed VPS integration work. Retarget to `main` only after the dependency is merged and reconciled. No backend, web, production deployment or shared CI changes.

```sh
python3 apps/mobile/tools/quality/verify.py --self-test
python3 apps/mobile/tools/quality/verify.py --design-only --offline
# After the integration code and all three test suites are pushed:
python3 apps/mobile/tools/quality/verify.py --check-only
python3 apps/mobile/tools/quality/verify.py --offline
# Only against an explicitly approved test HTTPS origin:
python3 apps/mobile/tools/quality/verify.py --api-origin https://test.example.invalid
```

The default gate checks the OpenAPI SHA-256 and native operation ID/method/path parity, requires all three named integration suites, then runs pub get/analyze/test sequentially for the shared package and all three applications. `--design-only` intentionally does not qualify integration. The optional public HTTP smoke exercises service metadata, job search, a returned job detail and keyset cursor where available; verifies the relevant response schema and confidentiality marker; performs no mutations, uses no credentials and prints no response bodies. Empty results are reported as unexercised rather than passing details/pagination. Use a seeded isolated test deployment for coverage.

## Remaining acceptance gates

- [ ] Execute the script and capture exit statuses and logs; no verified run on the VPS in this change.
- [ ] Authenticated end-to-end journeys with synthetic accounts and disposable backend database (candidate apply/withdraw; employer staffing; staff review/publication, role rejection, expiry, conflict and retries).
- [ ] Full account registration/confirmation/recovery, CV device picker and upload, employer communication and organization forms, remaining UI routes.
- [ ] Golden baselines from approved Figma, multiple viewports, RTL, keyboard, safe areas and accessibility.
- [ ] Native Android and iOS builds, independent review and owner acceptance. No automatic deployment or merge.

The response validator is intentionally limited to the public-read subset used by this smoke; it is not a complete OpenAPI validator. No claims of successful real backend integration follow from the mock suite or script creation alone.
