# ALRABEE Web — WEB-00
Next.js / TypeScript / CSS Modules / TanStack Query; locally bundled Tajawal and RTL. Reference: imported original Figma file https://www.figma.com/design/4PAZIsRSecysp3zk1iZb7g/Untitled, home node 1:15, component nodes 1:2/1:4/1:6/1:8, logo 1:18. Original SVG downloaded via Figma asset endpoint; no temporary URL at runtime.
- npm ci; npm run dev; npm run typecheck; npm run build
- npm run storybook; npm run build:storybook; npx playwright install chromium; npm run test:e2e
The development root is deliberately not presented as the finished homepage. Storybook data is synthetic; WEB-01 implements the homepage and public API. No backend contracts or other apps modified. Extension components and pixel comparison to Figma remain acceptance gates.

## Reproducible Figma comparison
Export isolated component PNGs from the imported design to a local directory (primary-1-2.png, accent-1-4.png, input-1-6.png, job-1-8.png). Start Storybook on port 6006, then run `FIGMA_REFERENCE_DIR=/path/to/reference npm run compare:figma`. The script writes actual and difference PNGs plus report.json under test-results/figma; append `-- --require-exact` to reject any pixel mismatch. The test-only canvas is #e5e5e5 to match isolated Figma exports. This is a strict pixel measurement including antialiasing, not a subjective accuracy score or an approved tolerance.

VPS verification (2026-12-08): TypeScript, Next.js production build and Storybook build passed; Playwright 4/4 passed after installing Chromium Linux libraries. Original logo 44x44. Exact pixel comparison: primary 886/14400 different, accent 444/14400, input 1241/18468, job card 3066/50616; dimensions match. Visual gate remains open (font rasterization, alignment and borders differ); extension components, responsive/visual qualification and independent review remain open. No full-page acceptance or backend integration claimed.
