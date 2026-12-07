# Persistence boundary
11 relational record types and individual EF configurations under schema recruitment. Records are storage models, not REST DTOs or domain aggregates. Membership, saved job and application uniqueness; composite FKs enforce document ownership and job organization consistency. Authorization, password hashing, verified identity, workflow transitions and retention policy remain separate application features. No real user seed or automatic migration at API startup.

Generate and review migrations using the pinned dotnet-ef tool in backend; set ALRABEE_MIGRATION_CONNECTION explicitly to a disposable database. Use PostgreSQL integration CI to validate migration, constraints and rollback. Never roll back a production migration without an approved recovery plan.

