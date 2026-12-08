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

## Centralized role flows (current design)
170 active frames (85 per platform). 34 legacy employer frames are hidden/archived and MUST NOT be implemented.

| Board | Web | Mobile |
|---|---|---|
| Candidate extension (13 each) | 14:175 | 14:853 |
| Employer staffing requests (10 each) | 21:869 | 21:1268 |
| Admin core (25 each) | 14:2535 | 14:4060 |
| Admin centralized recruitment (14 each) | 21:1568 | 21:2356 |
| Shared accounts/states (13 each) | 14:4981 | 14:5438 |

Employer R01–R10: own requests, submit, details, clarify, confirmation, cancellation request, administration messages, contact details, notifications, registration. No direct job publication or applicant management. Admin A26–A39: request queue, details, decision, draft, publish, edit, close, applicants, applicant detail, decision, interview, messages, cancellation queue/decision. See [product decision](centralized-recruitment.md).

Owner acceptance, complete visual review and prototype wiring remain pending. UI agent extracts actual spacing, typography and assets, sets baselines with synthetic fixtures and submits visual diff reports per screen. Backend agent must not implement UI.

## Current API integration
Use [ui-api-integration.md](ui-api-integration.md) and the versioned OpenAPI. BE-20 supplies the candidate application list; UI integration and acceptance are still required.
