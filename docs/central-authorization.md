# BE-03 — centralized authorization (first slice)

Deny by default in Domain; server-derived actor, verified staff MFA and explicit permission grants. Public Candidate/Employer accounts never become staff from company membership or caller-supplied grants. Employer actions are limited to own organization staffing requests; candidate operations are limited to own records. Only staff with a specific permission may review staffing, prepare/publish/edit/close ads, manage applications or access candidate documents.

Application resource authorization reads authoritative ownership evidence via IResourceAccessReader. Membership evidence must be scoped to the current actor and target organization; a caller-supplied organization ID is not proof. Use cases must enforce state transitions and repeat authorization within the write transaction where concurrent ownership/grant changes matter. Public job browsing is a separate read-only use case, not included in the privileged operation enum.

This slice does not yet implement staff provisioning, staff authentication, MFA proof, persistence of grants, EF ownership readers, HTTP endpoint policies or staff audit logging. No business endpoints are exposed by this policy alone. No UI modifications. Privileges are deliberately independent: publish does not imply edit, close or read CVs.
