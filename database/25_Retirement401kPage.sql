/* =====================================================================
   FinSight — 401k What-If page
   Grants the Administrator security level access to the new
   'reports.401k' page. Run after 03_SeedData.sql (any time).
   ===================================================================== */

DECLARE @AdminLevelId INT = (SELECT SecurityLevelId FROM dbo.SecurityLevels WHERE Name = 'Administrator');
IF @AdminLevelId IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM dbo.PagePermissions WHERE SecurityLevelId = @AdminLevelId AND PageKey = 'reports.401k')
    INSERT dbo.PagePermissions (SecurityLevelId, PageKey, CanView) VALUES (@AdminLevelId, 'reports.401k', 1);
GO
