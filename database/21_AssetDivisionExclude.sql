/* =====================================================================
   FinSight — Asset division: exclude flag
   Adds Assets.ExcludeFromDivision so an asset can be flagged as "not part
   of the overall division % analysis" and assigned 100% to one person.
   Run after 20_Assets.sql.
   ===================================================================== */

IF COL_LENGTH('dbo.Assets', 'ExcludeFromDivision') IS NULL
BEGIN
    ALTER TABLE dbo.Assets
        ADD ExcludeFromDivision BIT NOT NULL
            CONSTRAINT DF_Assets_ExcludeFromDivision DEFAULT(0);
END
GO

-- Re-issue GetByOwner to surface the new column.
CREATE OR ALTER PROCEDURE dbo.usp_Asset_GetByOwner
    @OwnerUserId INT
AS
BEGIN
    SET NOCOUNT ON;
    SELECT a.AssetId, a.OwnerUserId, a.AssetTypeId, at.Name AS AssetTypeName,
           a.Name, a.Description, a.IsLiquid, a.Value, a.ValueAsOf, a.CreatedUtc,
           a.ExcludeFromDivision
    FROM dbo.Assets a
    LEFT JOIN dbo.AssetTypes at ON at.AssetTypeId = a.AssetTypeId
    WHERE a.OwnerUserId = @OwnerUserId
    ORDER BY a.Name;
END
GO

-- Dedicated setter so the Asset Division page can toggle the flag without
-- touching the rest of the asset (and so usp_Asset_Upsert preserves it).
CREATE OR ALTER PROCEDURE dbo.usp_Asset_SetExcludeFromDivision
    @AssetId             INT,
    @OwnerUserId         INT,
    @ExcludeFromDivision BIT
AS
BEGIN
    SET NOCOUNT ON;
    UPDATE dbo.Assets
    SET ExcludeFromDivision = @ExcludeFromDivision
    WHERE AssetId = @AssetId AND OwnerUserId = @OwnerUserId;
END
GO
