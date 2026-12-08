# BE-01 registration foundation (partial)

Public registration accepts exactly Candidate or Employer. No public role grants platform administrative permissions. Email normalization is ASCII-only at present (punycode domains accepted where syntactically valid), display names support Arabic; passwords are 12–128 UTF-16 code units and are not trimmed. These are initial policy decisions, subject to owner/product review.

Infrastructure uses ASP.NET Core Identity's salted versioned password format (210,000 iterations) and recognizes legacy hashes requiring rehash. Verification tokens use 32 cryptographically random bytes; only the SHA-256 digest is stored. Tokens expire after 30 minutes. The registration store creates user, public account and digest in one transaction. Confirmation claims an unconsumed, unexpired digest and confirms the user in one transaction. The third EF migration adds the public account and verification tables without rewriting older migrations.

Resend rotates the stored digest using one conditional PostgreSQL update. Initial per-account cooldown is 2 minutes. Unknown, malformed, confirmed or throttled requests produce no internal delivery. Delivery uses the registered address, never an arbitrary supplied address. Confirmation and rotation compete for the same verification row; a replaced token is invalid. The public API must not serialize delivery outcomes or secrets, and must acknowledge requests uniformly.

PostgreSQL integration scenarios exercise duplicate registration, concurrent confirmation, expiry, resend boundary, concurrent resend, confirmation/rotation race and privileged-kind rejection.

Still pending: production email delivery and failure recovery, public HTTP routes and OpenAPI, IP/global abuse limits, and HTTP response privacy tests. No live registration endpoints or production migration; no UI changes. The per-account cooldown alone is not comprehensive abuse prevention.
