# MOB-00 design-export verification — 2026-12-13

- Input canvas SHA-256: 400467a0e07a04669da1729695e019f14073a6cd2b6d712b3f52618777e6cedd.
- FigmaToCode b6284ebd55b33ca841f9f2f9acb15c4b1b3eeb73; 85 exported / 85 active frames, zero recorded conversion errors/warnings. Manifest maps every frame to its generated widget.
- Flutter 3.44.0, Dart 3.12.0, Linux x64, 1.9 GiB RAM, no swap.
- candidate: offline pub get passed; analyze exit 0, no issues; widget test exit 0, all 36 catalog entries rendered.
- employer: offline pub get passed; analyze exit 0, no issues; widget test exit 0, all 23 entries rendered.
- admin: offline pub get passed; analyze exit 0, no issues; widget test exit 0, all 52 entries rendered.
- Unique count: 85 (13 shared repeated across each role). Three test cases iterate 111 entries at 390x844 and check for rendering exceptions.
- Initial parallel attempt aborted before executing tests; sequential rerun passed. The initial test did not prove pixel-level parity or correct fonts. The follow-up capture explicitly loads Tajawal Regular/Bold using FontLoader and records 111 actual Flutter renders; adaptive UI and functional/API behavior remain unverified.
- Native Android build not run: JDK / Android SDK unavailable on this VPS. iOS requires macOS/Xcode. Platform folders are scaffolds, not binaries. No production deployment.
- Approval and independent visual comparison pending; do not close MOB-00 solely on this evidence.

## Follow-up visual diagnostic

All 85 original active frames were reconstructed from the Figma canvas geometry and glyph paths. All three font-loaded capture tests passed (36, 23, 52 captures). At 390×844, comparing 85 unique Flutter captures to the reconstructed SVG references composited over white: mean absolute RGB channel error 3.283/255; mean changed pixels 2.894% (max RGB channel difference >24), worst screen A26 3.864%. This is a diagnostic measurement, **not** an official Figma export, calibrated comparison, or owner-approved visual threshold. See visual-diagnostics.json for per-frame results.
