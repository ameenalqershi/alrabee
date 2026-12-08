# Roadmap and acceptance
Trello holds the original 82 numbered tasks plus BE-20 and their scope, dependency IDs and acceptance criteria. BE-01–20 are merged; acceptance and release gates remain tracked in Trello. Planning is not implementation.

| Track | IDs | Count |
|---|---|---:|
| Architecture | ARC-01–05 | 5 |
| Foundation | FND-01–07 | 7 |
| Backend | BE-01–20 | 20 |
| Independent Web UI | WEB-00–14 | 15 |
| Independent Mobile UI | MOB-00–14 | 15 |
| Independent Admin UI | ADM-00–08 | 9 |
| QA and operations | QA-01–08 | 8 |
| Release | REL-01–04 | 4 |

Order: foundation + contracts → FND-07 centralized data migration → identity/organizations and BE-03 deny-by-default authorization → BE-18 staffing requests → admin-only jobs/search → applications/admin status → notifications/moderation and BE-19 coordination → integration/security → staging → owner approval. UI runs in parallel against contracts and fixtures. No releases before independent review and visual evidence. No dates imposed without owner approval.

Current backend qualification: [backend-handoff-ar.md](backend-handoff-ar.md).
