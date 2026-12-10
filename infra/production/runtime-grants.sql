-- Dedicated AlRabee database only. Execute as migration/schema owner in one transaction,
-- after provisioning the NOLOGIN alrabee_runtime group and applying migrations.
DO $$
BEGIN
  IF NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname='alrabee_runtime' AND NOT rolcanlogin
     AND NOT rolsuper AND NOT rolcreatedb AND NOT rolcreaterole AND NOT rolreplication AND NOT rolbypassrls)
     OR EXISTS (SELECT 1 FROM pg_auth_members m JOIN pg_roles r ON r.oid=m.member WHERE r.rolname='alrabee_runtime')
     OR EXISTS (SELECT 1 FROM pg_namespace n JOIN pg_roles r ON r.oid=n.nspowner WHERE n.nspname IN ('public','recruitment') AND r.rolname='alrabee_runtime')
     OR EXISTS (SELECT 1 FROM pg_class c JOIN pg_roles r ON r.oid=c.relowner WHERE r.rolname='alrabee_runtime')
  THEN RAISE EXCEPTION 'Runtime group missing, privileged, inherited, or owner'; END IF;
  IF (SELECT count(*) FROM public."__EFMigrationsHistory") <> 26
     OR (SELECT count(*) FROM information_schema.tables WHERE table_schema='recruitment' AND table_type='BASE TABLE') <> 38
  THEN RAISE EXCEPTION 'Review grants for new schema before applying'; END IF;
END $$;
REVOKE CREATE ON SCHEMA public, recruitment FROM PUBLIC;
REVOKE ALL ON SCHEMA public, recruitment FROM alrabee_runtime;
GRANT USAGE ON SCHEMA public, recruitment TO alrabee_runtime;
REVOKE ALL ON ALL TABLES IN SCHEMA recruitment FROM PUBLIC, alrabee_runtime;
REVOKE ALL ON TABLE public."__EFMigrationsHistory" FROM PUBLIC, alrabee_runtime;
GRANT SELECT ON public."__EFMigrationsHistory" TO alrabee_runtime;
-- All current recruitment tables explicitly classified. Future tables receive no implicit grant.
-- PublicAccountContact adds only nullable PhoneNumber to PublicAccounts, already classified
-- SELECT/INSERT/UPDATE for own-account registration and privacy; no grant expansion.
GRANT SELECT, INSERT, UPDATE ON
 recruitment."Users", recruitment."PublicAccounts", recruitment."EmailVerifications",
 recruitment."PublicSessions", recruitment."RefreshGrants", recruitment."PasswordRecoveries",
 recruitment."CredentialThrottles", recruitment."StaffAccounts", recruitment."StaffSessions",
 recruitment."Profiles", recruitment."Organizations", recruitment."Memberships",
 recruitment."Jobs", recruitment."DocumentSecurity", recruitment."Applications",
 recruitment."ApplicationOutbox", recruitment."Notifications", recruitment."NotificationPreferences",
 recruitment."JobReports", recruitment."ErasureRequests", recruitment."WorkerLeases",
 recruitment."StaffingRequests", recruitment."Interviews", recruitment."StaffPermissions"
 TO alrabee_runtime;
GRANT DELETE ON recruitment."EmailVerifications", recruitment."PublicSessions",
 recruitment."RefreshGrants", recruitment."PasswordRecoveries", recruitment."CredentialThrottles",
 recruitment."StaffSessions", recruitment."Profiles", recruitment."SavedJobs",
 recruitment."Notifications", recruitment."NotificationPreferences", recruitment."StaffPermissions"
 TO alrabee_runtime;
-- Append-only evidence and immutable document metadata (no UPDATE/DELETE/TRUNCATE).
GRANT SELECT, INSERT ON recruitment."Documents", recruitment."ApplicationEvaluations",
 recruitment."ApplicationCvSnapshots", recruitment."AuditEvents", recruitment."StaffingMessages",
 recruitment."InterviewHistory", recruitment."JobHistory", recruitment."ModerationDecisions",
 recruitment."OrganizationReviews", recruitment."StaffingDecisions", recruitment."StaffingEmployerActions",
 recruitment."StaffingSubmissions", recruitment."StatusHistory", recruitment."SavedJobs"
 TO alrabee_runtime;
