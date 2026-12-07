# Independent UI handoff
Figma: https://www.figma.com/design/hmUQWqFFLdPFgC8x1425fN
Approved concept: Charcoal/Orange, Tajawal, Arabic RTL. Desktop 1440×1024, mobile 390×844. Exact visual parity must be tested; these are target viewports, not a guarantee of pixel equality across engines.

| Screen | Web node | Mobile node |
|---|---|---|
| Home | 1:15 | 1:457 |
| Explore | 1:73 | 1:496 |
| Job detail | 1:128 | 1:532 |
| Apply | 1:159 | 1:563 |
| Confirmation | 1:186 | 1:593 |
| Applications | 1:207 | 1:617 |
| Saved jobs | 1:233 | 1:647 |
| Profile | 1:262 | 1:680 |
| Login | 1:289 | 1:710 |
| Registration | 1:310 | 1:734 |
| Employer dashboard | 1:335 | 1:762 |
| Publish job | 1:380 | 1:799 |
| Manage candidates | 1:407 | 1:829 |

Platform-admin screens are not included in this baseline. ADM-00 requires approval of additional desktop and mobile designs. The UI agent extracts actual spacing, typography and assets, sets baselines with synthetic fixtures and submits visual diff reports per screen. Backend agent must not implement or redesign UI.
