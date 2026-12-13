# MOB-00 design-export verification — 2026-12-13

- Input canvas SHA-256: 400467a0e07a04669da1729695e019f14073a6cd2b6d712b3f52618777e6cedd.
- FigmaToCode b6284ebd55b33ca841f9f2f9acb15c4b1b3eeb73; 85 exported / 85 active frames, zero recorded conversion errors/warnings. Manifest maps every frame to its generated widget.
- Flutter 3.44.0, Dart 3.12.0, Linux x64, 1.9 GiB RAM, no swap.
- candidate: offline pub get passed; analyze exit 0, no issues; widget test exit 0, all 36 catalog entries rendered.
- employer: offline pub get passed; analyze exit 0, no issues; widget test exit 0, all 23 entries rendered.
- admin: offline pub get passed; analyze exit 0, no issues; widget test exit 0, all 52 entries rendered.
- Unique count: 85 (13 shared repeated across each role). Three test cases iterate 111 entries at 390x844 and check for rendering exceptions.
- Initial parallel attempt aborted before executing tests; sequential rerun passed. The test does not prove pixel-level parity, correct fonts in test renderer, responsive UI, or functional/API behavior.
- Native Android build not run: JDK / Android SDK unavailable on this VPS. iOS requires macOS/Xcode. Platform folders are scaffolds, not binaries. No production deployment.
- Approval and independent visual comparison pending; do not close MOB-00 solely on this evidence.
