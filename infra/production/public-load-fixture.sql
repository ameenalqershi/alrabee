-- Only for the disposable, newly migrated CI database.
BEGIN;
INSERT INTO recruitment."Users" ("Id","NormalizedEmail","DisplayName","CreatedAt","EmailConfirmed")
VALUES ('85b0382f-3c8b-4e76-b2e2-8a56dceebcc1','SYNTHETIC-HTTP@EXAMPLE.INVALID','Synthetic staff fixture',now(),true),
 ('85b0382f-3c8b-4e76-b2e2-8a56dceebcc5','SYNTHETIC-REQUESTER@EXAMPLE.INVALID','Synthetic requester fixture',now(),true);
INSERT INTO recruitment."Organizations" ("Id","Name","Status","CreatedAt")
VALUES ('85b0382f-3c8b-4e76-b2e2-8a56dceebcc2','Synthetic organization','Verified',now());
WITH origins AS (
 INSERT INTO recruitment."StaffingRequests"
 ("Id","OrganizationId","SubmittedByUserId","Title","Headcount","City","EmploymentType","Requirements","Status","Revision","CreatedAt","UpdatedAt")
 SELECT gen_random_uuid(),'85b0382f-3c8b-4e76-b2e2-8a56dceebcc2','85b0382f-3c8b-4e76-b2e2-8a56dceebcc5',
 CASE WHEN n=1 THEN 'فريدبحثتجريبي' ELSE 'Synthetic ordinary engineer' END,1,'عدن','FullTime','Synthetic','Approved',0,now()-interval '1 day',now()
 FROM generate_series(1,5000) n RETURNING "Id","Title"
)
INSERT INTO recruitment."Jobs" ("Id","OrganizationId","StaffingRequestId","CreatedByAdminId","PublishedByAdminId","Title","Description","City","EmploymentType","Status","Revision","CreatedAt","PublishedAt")
SELECT CASE WHEN "Title"='فريدبحثتجريبي' THEN '85b0382f-3c8b-4e76-b2e2-8a56dceebcc3'::uuid ELSE gen_random_uuid() END,
'85b0382f-3c8b-4e76-b2e2-8a56dceebcc2',"Id",'85b0382f-3c8b-4e76-b2e2-8a56dceebcc1','85b0382f-3c8b-4e76-b2e2-8a56dceebcc1',"Title",'Synthetic public description','عدن','FullTime','Published',0,now()-interval '1 day',now()-interval '1 hour'
FROM origins;
-- New WorkMode contract: one explicitly remote eligible ad; the other ads remain legacy null.
UPDATE recruitment."Jobs" SET "WorkMode"='Remote',"Category"='تقنية',"MinimumExperienceYears"=3
WHERE "Id"='85b0382f-3c8b-4e76-b2e2-8a56dceebcc3';
COMMIT;
VACUUM (ANALYZE) recruitment."Jobs";
ANALYZE recruitment."StaffingRequests";
