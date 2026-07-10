/* =====================================================================
   FinSight — Spousal Support what-if page
   Grants the Administrator security level access to the new
   'reports.spousal' page. Run after 03_SeedData.sql (any time).
   ===================================================================== */

DECLARE @AdminLevelId INT = (SELECT SecurityLevelId FROM dbo.SecurityLevels WHERE Name = 'Administrator');
IF @AdminLevelId IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM dbo.PagePermissions WHERE SecurityLevelId = @AdminLevelId AND PageKey = 'reports.spousal')
    INSERT dbo.PagePermissions (SecurityLevelId, PageKey, CanView) VALUES (@AdminLevelId, 'reports.spousal', 1);
GO
