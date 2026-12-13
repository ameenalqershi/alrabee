# Mobile integration checkpoint — 2026-12-13

Owner decisions: no public company directory/profile (C14/C15); staff A24 includes MFA, A25 not navigable; preserve generated Flutter widgets via reproducible slot adapter. 26 generated frames have optional live slots; original preview preserved. 100 native operation entries derived from canonical OpenAPI.

## Evidence
Flutter 3.44.0 / Dart 3.12.0, shared suite executed sequentially: **21 passed** (9 contract mock, 4 widget binding, 8 workflow tests). The first run exposed Material ink assertion in the application form. The live slot now inserts a transparent Material ancestor; all 21 tests passed on rerun. These are mock/client and widget tests, not authenticated live backend integration.

## Open
Register/confirm/recovery, native CV picking and upload, remaining candidate, employer and staff routes; secure storage, complete state and routing, real HTTPS integration, original Figma acceptance/Golden tests, Android/iOS builds. No backend or web change. Keep draft and independent review.
