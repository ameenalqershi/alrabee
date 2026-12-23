# AlRabee Flutter design export — MOB-00

Three independent Flutter design previews: candidate (23 role-specific + 13 shared), employer (10 + 13 shared), admin (39 + 13 shared). 85 unique active source frames; shared widgets are reused. No archived employer privileges. Android, iOS and web project scaffolds are present. This is a design export, not a production app: screen catalog navigation uses static synthetic Figma content; authentication, API integration, real actions, accessibility, responsive reflow and visual acceptance remain pending.

## Source and regeneration

Source: /root/ALRABEE-Import.fig, archived canvas.fig is included here. Canvas SHA-256: 400467a0e07a04669da1729695e019f14073a6cd2b6d712b3f52618777e6cedd. FigmaToCode upstream pinned to b6284ebd55b33ca841f9f2f9acb15c4b1b3eeb73. Node 22+ with zstd support is required; run `bash tools/exporter/regenerate.sh` from this directory. Generated Dart and manifest are committed; external generator checkout, node_modules and decoded intermediates are ignored. Do not edit generated screens by hand. The shared package registers Tajawal Regular/Bold under OFL (license in assets/fonts). Design frames use fixed 390×844 dimensions and native Flutter text, containers and paths; the preview scales them to fit rather than claiming adaptive production layouts.

## Verify

Flutter 3.44.0 / Dart 3.12.0. For each of candidate, employer, admin, run `flutter pub get`, `flutter analyze --no-pub`, `flutter test --no-pub --concurrency=1`. Run tests sequentially on limited RAM servers. Each test renders the full role-specific and shared catalog with actual Tajawal fonts. See the diagnostic workflow below; reconstructed references are not official Figma pixel baselines. For Android use a configured JDK and Android SDK, and for iOS use macOS/Xcode.

Refer to docs/design-handoff.md and docs/ui-api-integration.md at repository root for production acceptance. No backend, contract or web changes.

## Reproduce diagnostic images

After regeneration, run from this directory: `(cd design && node ../tools/exporter/render-references.mjs decoded.json /tmp/alrabee-mobile-refs)`. For each role run `flutter test --no-pub --concurrency=1 --dart-define=EXPORT_DESIGN_EVIDENCE=true` inside the app; PNGs are written to each app build/design-evidence. Run `node tools/exporter/compare-visuals.mjs /tmp/alrabee-mobile-refs`. The report is diagnostic only, using reconstructed Figma glyph outlines and geometry; no official screenshot calibration or independent acceptance is implied.

## Live verification against a development backend

Two opt-in checks run the real apps and API layer against a local development backend (never production). Both are skipped unless their settings are given, so offline `flutter test` runs are unaffected. Use synthetic accounts only.

1. API journey (package): `ALRABEE_LIVE_API=https://127.0.0.1:8443 ALRABEE_LIVE_CA=<dev ca.crt> ALRABEE_LIVE_MAILPIT=http://127.0.0.1:8025 ALRABEE_LIVE_ADMIN=<json with email, password, seed> flutter test --no-pub test/live` in `packages/alrabee_design`. It registers an employer and a candidate, verifies an organization, approves a staffing request, publishes a job, uploads a CV, applies, evaluates, schedules and confirms an interview, accepts, and signs every role out.
2. UI tour (each app): generate a Linux runner once (`flutter create --platforms=linux .`), trust the dev CA in the system store, start an X server (for example `Xvfb :99`), then run `DISPLAY=:99 flutter test integration_test -d linux --dart-define=ALRABEE_API_ORIGIN=https://127.0.0.1:8443 --dart-define=TOUR_EMAIL=… --dart-define=TOUR_PASSWORD=…` (staff also `--dart-define=TOUR_TOTP_SEED=…`; add `--dart-define=TOUR_SHOTS=/tmp/shots` for screenshots, which needs ImageMagick `import`). The tour signs in, opens every navigation entry of the role and the first record of each list, fails on any uncaught exception or load-failure message, then signs out.
