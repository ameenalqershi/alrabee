# Required Figma source-first workflow — web UI

Owner instruction: use canvas.fig layer data, not guesses from screenshots. Current archive is /root/ALRABEE-Import.fig on authorized VPS; it is not committed. Reference source may change; verify its SHA-256 and active inventory before implementation. Current file has 170 active frames overall; web agent scope is 46 (23 candidate, 10 employer, 13 shared), excluding admin and archived frames. Do not assume the older 13-web-screen scope.

1. Extract canvas.fig from the original ZIP/FIG archive in a private work directory; use Node 24, npm ci and decode-fig.mjs (kiwi-schema 0.5.0). Keep original file immutable. Verify tree, parent IDs, layer positions, visible frames, dimensions and scope.
2. Resolve every component instance via symbolID, componentPropAssignments, symbolOverrides and derivedSymbolData (positions, sizes and glyphs). Record exact paint, border, radius, text, typography and transform. Use original path blobs for shapes, logo and Arabic glyphs. Do not scale the master blindly.
3. Run render-references.mjs against decoded.json and inventory.json. It exports each web screen and six symbols as an SVG and layer manifest, plus SHA256 inventory. This SVG is a source-derived measurement reference, never an application background. Current renderer supports the observed solid paints and flat symbol trees; new unsupported styles/overrides require explicit validation, not silent approximation.
4. Compare reconstructed SVG against any actual Figma PNG export at identical viewport/scale. Keep this calibration separate from application-vs-reference measurements. Report both strict comparisons (threshold 0, includeAA true); no claim of perfect visual parity solely because paths were extracted. Current calibration: home 97.8789605%, components 94.4336–98.5835%. Reconstructed references are provisional until calibrated; native Figma exports remain independent evidence.
5. Implement real semantic React/Next.js components, RTL/Tajawal, correct states and API integration. Compare runtime screen with original PNG where available and reconstructed SVG, inspect geometry and text, record mismatches. Respect approved confidentiality, consent and backend contracts; report deviations and do not silently change Figma or backend. No screenshot/SVG page backgrounds.
6. Run browser and API integration tests, record screenshot/diff, viewport, original source and commit hashes, update Trello. Keep draft until approved visual criteria, independent review and applicable live integration pass. Do not mark a task complete merely from geometry or a diagnostic metric.

Reproduction on authorized VPS:
- Copy this directory to an isolated private work directory (or use the existing /root/alrabee-web-design-analysis).
- npm ci
- Extract canvas.fig to original-canvas.fig with an archive extractor; do not overwrite the uploaded source.
- node decode-fig.mjs original-canvas.fig
- node render-references.mjs decoded.json svg-references

Current output /root/alrabee-web-design-analysis/svg-references: 46 screens + 6 symbols, 1819 expanded layers, 13869 glyphs, 389 unique path blobs used. All 52 SVG files passed XML parsing and viewBox/manifest checks. Header instance 1:25 resolves master 1:4 to 144x48 and exact current label "أرسل احتياجك الوظيفي". This supersedes the older label from the prior design version. No archive, raw glyph dump or rendered references committed.
