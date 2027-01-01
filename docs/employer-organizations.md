# BE-05 — employer organizations

Confirmed employers create up to ten owned organization records, each starts Pending. Contact email, international phone, city, name and optional HTTPS website are validated; they are contact claims, not proof of ownership or business legitimacy. No website is fetched. A record and Owner membership are created atomically with audit. Owner-only list and update; no member invitation, self-verification, job management or applicant/CV access. Suspended records remain visible to their owner, but cannot be edited or used for staffing requests. Editing verified contact data returns the organization to Pending; saving identical details changes nothing. These are initial policy choices. Pending organization membership retains the previously approved ability to submit staffing requests, not to publish jobs. Future BE-18 must check organization status and membership within its transaction.

Staff with ReviewOrganizations permission and live MFA session can list (50 per page, pass last ID as after) and review. A staff row lock and organization row lock serialize review with permission changes and owner edits. Pending -> Verified or Suspended; Verified -> Suspended; Suspended -> Pending. Review requires reason and matching version. Every review and verified-to-pending owner update has a decision history and audit. Verification is a human administrative judgment, not automatic external company verification. Old records retain their contact fields as nullable for migration compatibility; review to Verified requires complete valid details. No migration applied to production. HTTPS-only bearer and cookie routes; mutations on web require exact Origin and CSRF. No UI changes. Dedicated review history read API, company-member invitations and external verification are not included in this scope.

## Public company profile (WEB-COMPANIES)

Owners may add an optional sector (≤ 80 characters), a plain-text summary (≤ 600, line breaks allowed) and opt in
with `publicListing`. Migration `20261223004913_OrganizationPublicProfile` adds the three columns (default
`false`) and an index on `(Status, PublicListing, Name)`. Changing them follows the same review rule as other
contact data. Anonymous `GET /api/v1/organizations` (q, city, after, limit ≤ 50) and `GET /api/v1/organizations/{id}`
list only organizations that are both **Verified** and opted in, with their currently visible advertisements. Job
advertisements themselves still show the employer as "Confidential"; listing is the employer's explicit choice and
is off by default.

## Administration directory

`GET /api/v1/staff[/web]/accounts` (ManageUsers; q, kind Candidate|Employer, state Active|Suspended|Unconfirmed,
after, limit) and `/accounts/{id}` give staff the public-account directory and account detail (organizations,
counts). Erased accounts expose only their identifier and state. `GET /api/v1/staff[/web]/members` (ManageStaff)
lists staff members with their grants and last sign-in. Every read checks the live staff session and permission.
