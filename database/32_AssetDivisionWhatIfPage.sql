/* =====================================================================
   FinSight — Asset Division What-If page
   Grants the Administrator security level access to the new
   'assets.division-whatif' page. Run after 03_SeedData.sql (any time).
   ===================================================================== */

DECLARE @AdminLevelId INT = (SELECT SecurityLevelId FROM dbo.SecurityLevels WHERE Name = 'Administrator');
IF @AdminLevelId IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM dbo.PagePermissions WHERE SecurityLevelId = @AdminLevelId AND PageKey = 'assets.division-whatif')
    INSERT dbo.PagePermissions (SecurityLevelId, PageKey, CanView) VALUES (@AdminLevelId, 'assets.division-whatif', 1);
GO

