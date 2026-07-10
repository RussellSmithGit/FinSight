/* =====================================================================
   FinSight — Asset liquidity categories
   Adds a liquidity category: Liquid, Semi-liquid, Real Property, Household Goods.
   Run after 22_AssetShares.sql.
   ===================================================================== */

IF COL_LENGTH('dbo.Assets', 'LiquidityKind') IS NULL
BEGIN
    ALTER TABLE dbo.Assets
        ADD LiquidityKind TINYINT NOT NULL
            CONSTRAINT DF_Assets_LiquidityKind DEFAULT(1);
END
GO

EXEC(N'
UPDATE dbo.Assets
SET LiquidityKind = CASE
    WHEN AssetTypeId IN
    (
        SELECT AssetTypeId
        FROM dbo.AssetTypes
        WHERE Name LIKE N''%401k%'' OR Name LIKE N''%stock%''
    ) THEN 2
    WHEN IsLiquid = 1 THEN 1
    ELSE 3
END;

UPDATE a
SET LiquidityKind = 2,
    IsLiquid = 1
FROM dbo.Assets a
LEFT JOIN dbo.AssetTypes at ON at.AssetTypeId = a.AssetTypeId
WHERE a.ValueKind = 2
   OR at.Name LIKE N''%401k%''
   OR at.Name LIKE N''%stock%'';
');
GO

CREATE OR ALTER PROCEDURE dbo.usp_Asset_GetByOwner
    @OwnerUserId INT
AS
BEGIN
    SET NOCOUNT ON;
    SELECT a.AssetId, a.OwnerUserId, a.AssetTypeId, at.Name AS AssetTypeName,
           a.Name, a.Description, a.IsLiquid, a.LiquidityKind,
           a.ValueKind, a.Value, a.ValueAsOf,
           a.ShareQuantity, a.SharePrice, a.SharePriceAsOf,
           a.IsUnvestedStock, a.GrantDate, a.ExpectedVestingDate, a.ExpectedDivorceDate,
           a.TotalGrantedShares, a.TotalUnvestedShares,
           a.CreatedUtc, a.ExcludeFromDivision
    FROM dbo.Assets a
    LEFT JOIN dbo.AssetTypes at ON at.AssetTypeId = a.AssetTypeId
    WHERE a.OwnerUserId = @OwnerUserId
    ORDER BY a.Name;
END
GO

CREATE OR ALTER PROCEDURE dbo.usp_Asset_Upsert
    @AssetId              INT = NULL,
    @OwnerUserId          INT,
    @AssetTypeId          INT = NULL,
    @Name                 NVARCHAR(150),
    @Description          NVARCHAR(400) = NULL,
    @IsLiquid             BIT,
    @LiquidityKind        TINYINT = 1,
    @ValueKind            TINYINT = 1,
    @Value                DECIMAL(19,4),
    @ValueAsOf            DATE = NULL,
    @ShareQuantity        DECIMAL(19,6) = NULL,
    @SharePrice           DECIMAL(19,6) = NULL,
    @SharePriceAsOf       DATE = NULL,
    @IsUnvestedStock      BIT = 0,
    @GrantDate            DATE = NULL,
    @ExpectedVestingDate  DATE = NULL,
    @ExpectedDivorceDate  DATE = NULL,
    @TotalGrantedShares   DECIMAL(19,6) = NULL,
    @TotalUnvestedShares  DECIMAL(19,6) = NULL
AS
BEGIN
    SET NOCOUNT ON;

    SET @LiquidityKind = CASE
        WHEN @LiquidityKind = 2 THEN 2
        WHEN @LiquidityKind = 3 THEN 3
        WHEN @LiquidityKind = 4 THEN 4
        ELSE 1
    END;
    SET @IsLiquid = CASE WHEN @LiquidityKind IN (3, 4) THEN 0 ELSE 1 END;

    IF @ValueKind <> 2
    BEGIN
        SET @ShareQuantity = NULL;
        SET @SharePrice = NULL;
        SET @SharePriceAsOf = NULL;
        SET @IsUnvestedStock = 0;
        SET @GrantDate = NULL;
        SET @ExpectedVestingDate = NULL;
        SET @ExpectedDivorceDate = NULL;
        SET @TotalGrantedShares = NULL;
        SET @TotalUnvestedShares = NULL;
    END
    ELSE IF @IsUnvestedStock = 0
    BEGIN
        SET @GrantDate = NULL;
        SET @ExpectedVestingDate = NULL;
        SET @ExpectedDivorceDate = NULL;
        SET @TotalGrantedShares = NULL;
        SET @TotalUnvestedShares = NULL;
    END

    IF @AssetId IS NULL
    BEGIN
        INSERT dbo.Assets
        (
            OwnerUserId, AssetTypeId, Name, Description, IsLiquid, LiquidityKind,
            ValueKind, Value, ValueAsOf, ShareQuantity, SharePrice, SharePriceAsOf,
            IsUnvestedStock, GrantDate, ExpectedVestingDate, ExpectedDivorceDate,
            TotalGrantedShares, TotalUnvestedShares
        )
        VALUES
        (
            @OwnerUserId, @AssetTypeId, @Name, @Description, @IsLiquid, @LiquidityKind,
            @ValueKind, @Value, @ValueAsOf, @ShareQuantity, @SharePrice, @SharePriceAsOf,
            @IsUnvestedStock, @GrantDate, @ExpectedVestingDate, @ExpectedDivorceDate,
            @TotalGrantedShares, @TotalUnvestedShares
        );
        SELECT CAST(SCOPE_IDENTITY() AS INT) AS AssetId;
    END
    ELSE
    BEGIN
        UPDATE dbo.Assets
        SET AssetTypeId         = @AssetTypeId,
            Name                = @Name,
            Description         = @Description,
            IsLiquid            = @IsLiquid,
            LiquidityKind       = @LiquidityKind,
            ValueKind           = @ValueKind,
            Value               = @Value,
            ValueAsOf           = @ValueAsOf,
            ShareQuantity       = @ShareQuantity,
            SharePrice          = @SharePrice,
            SharePriceAsOf      = @SharePriceAsOf,
            IsUnvestedStock     = @IsUnvestedStock,
            GrantDate           = @GrantDate,
            ExpectedVestingDate = @ExpectedVestingDate,
            ExpectedDivorceDate = @ExpectedDivorceDate,
            TotalGrantedShares  = @TotalGrantedShares,
            TotalUnvestedShares = @TotalUnvestedShares
        WHERE AssetId = @AssetId AND OwnerUserId = @OwnerUserId;
        SELECT @AssetId AS AssetId;
    END
END
GO
