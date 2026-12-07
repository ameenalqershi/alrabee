# Agent operating contract
- Trello: https://trello.com/b/ttF40Klr — source of task status. Figma: https://www.figma.com/design/hmUQWqFFLdPFgC8x1425fN — source of the current centralized recruitment design; archived employer management screens are obsolete.
- Start from updated main. Reserve one task in Active, record owner and dependencies, branch `feature/<task-id>`. Open a small PR with evidence and acceptance results. Do not close on unverified claims.
- Backend agent owns `backend/`, `contracts/`, `infra/`, `tests/backend/` and backend CI. Backend must not create or alter UI code, layouts or assets in `apps/` or `design/`.
- Independent UI agent owns `apps/web/`, `apps/mobile/`, `apps/admin/`, `design/`, `tests/visual/`. UI agent must not modify backend business logic or contracts without a reviewed change request. Shared files require coordination with the owner.
- Frontend implementation: real editable UI components, exact approved Tajawal/RTL design tokens and original SVG assets. Screenshot comparisons with stable fixtures, viewport and font configuration; no screenshot backgrounds; visual threshold agreed with owner. Platform admin screens exist; owner acceptance and visual qualification are required before UI implementation.
- Never commit secrets, real CVs, production data, signing keys or personal data. Use synthetic fixtures. Keep changes scoped; CI and independent review required.
- No automatic publication or deployment. Owner approval for production launch and license.

- Mandatory product rule: see `docs/centralized-recruitment.md`. Employers may submit/track their own staffing requests, provide clarifications and request cancellation. Only authorized AlRabee administration may create/edit/publish/close job ads and manage candidate applications/CVs. Reject direct employer API attempts even for organization owners. FND-07 adds a new migration; never rewrite an already merged migration. Do not implement obsolete recruiter privileges.
