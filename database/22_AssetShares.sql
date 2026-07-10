/* =====================================================================
   FinSight — Share-based assets and unvested stock coverture
   Adds support for assets valued by share count * price/share, plus
   unvested stock grant dates used to calculate the marital share count.
   Run after 21_AssetDivisionExclude.sql.
   ===================================================================== */

IF COL_LENGTH('dbo.Assets', 'ValueKind') IS NULL
BEGIN
    ALTER TABLE dbo.Assets
        ADD ValueKind TINYINT NOT NULL
            CONSTRAINT DF_Assets_ValueKind DEFAULT(1);
END
GO

IF COL_LENGTH('dbo.Assets', 'ShareQuantity') IS NULL
BEGIN
    ALTER TABLE dbo.Assets ADD ShareQuantity DECIMAL(19,6) NULL;
END
GO

IF COL_LENGTH('dbo.Assets', 'SharePrice') IS NULL
BEGIN
    ALTER TABLE dbo.Assets ADD SharePrice DECIMAL(19,6) NULL;
END
GO

IF COL_LENGTH('dbo.Assets', 'SharePriceAsOf') IS NULL
BEGIN
    ALTER TABLE dbo.Assets ADD SharePriceAsOf DATE NULL;
END
GO

IF COL_LENGTH('dbo.Assets', 'IsUnvestedStock') IS NULL
BEGIN
    ALTER TABLE dbo.Assets
        ADD IsUnvestedStock BIT NOT NULL
            CONSTRAINT DF_Assets_IsUnvestedStock DEFAULT(0);
END
GO

IF COL_LENGTH('dbo.Assets', 'GrantDate') IS NULL
BEGIN
    ALTER TABLE dbo.Assets ADD GrantDate DATE NULL;
END
GO

IF COL_LENGTH('dbo.Assets', 'ExpectedVestingDate') IS NULL
BEGIN
    ALTER TABLE dbo.Assets ADD ExpectedVestingDate DATE NULL;
END
GO

IF COL_LENGTH('dbo.Assets', 'ExpectedDivorceDate') IS NULL
BEGIN
    ALTER TABLE dbo.Assets ADD ExpectedDivorceDate DATE NULL;
END
GO

IF COL_LENGTH('dbo.Assets', 'TotalGrantedShares') IS NULL
BEGIN
    ALTER TABLE dbo.Assets ADD TotalGrantedShares DECIMAL(19,6) NULL;
END
GO

IF COL_LENGTH('dbo.Assets', 'TotalUnvestedShares') IS NULL
BEGIN
    ALTER TABLE dbo.Assets ADD TotalUnvestedShares DECIMAL(19,6) NULL;
END
GO

IF COL_LENGTH('dbo.AssetAssignments', 'ShareQuantity') IS NULL
BEGIN
    ALTER TABLE dbo.AssetAssignments ADD ShareQuantity DECIMAL(19,6) NULL;
END
GO

CREATE OR ALTER PROCEDURE dbo.usp_Asset_GetByOwner
    @OwnerUserId INT
AS
BEGIN
    SET NOCOUNT ON;
    SELECT a.AssetId, a.OwnerUserId, a.AssetTypeId, at.Name AS AssetTypeName,
           a.Name, a.Description, a.IsLiquid, a.ValueKind, a.Value, a.ValueAsOf,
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
            OwnerUserId, AssetTypeId, Name, Description, IsLiquid,
            ValueKind, Value, ValueAsOf, ShareQuantity, SharePrice, SharePriceAsOf,
            IsUnvestedStock, GrantDate, ExpectedVestingDate, ExpectedDivorceDate,
            TotalGrantedShares, TotalUnvestedShares
        )
        VALUES
        (
            @OwnerUserId, @AssetTypeId, @Name, @Description, @IsLiquid,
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

CREATE OR ALTER PROCEDURE dbo.usp_AssetAssignment_GetByOwner
    @OwnerUserId INT
AS
BEGIN
    SET NOCOUNT ON;
    SELECT aa.AssetAssignmentId, aa.AssetId, aa.UserId, u.FullName AS UserName,
           aa.[Percent], aa.ShareQuantity
    FROM dbo.AssetAssignments aa
    JOIN dbo.Assets a ON a.AssetId = aa.AssetId
    JOIN dbo.Users u  ON u.UserId  = aa.UserId
    WHERE a.OwnerUserId = @OwnerUserId
    ORDER BY aa.AssetId, u.FullName;
END
GO

CREATE OR ALTER PROCEDURE dbo.usp_AssetAssignment_Set
    @OwnerUserId INT,
    @AssetId     INT,
    @UserId      INT,
    @Percent     DECIMAL(5,2)
AS
BEGIN
    SET NOCOUNT ON;

    IF NOT EXISTS (SELECT 1 FROM dbo.Assets WHERE AssetId = @AssetId AND OwnerUserId = @OwnerUserId)
        RETURN;

    IF @Percent IS NULL OR @Percent <= 0
    BEGIN
        DELETE FROM dbo.AssetAssignments WHERE AssetId = @AssetId AND UserId = @UserId;
        RETURN;
    END

    IF EXISTS (SELECT 1 FROM dbo.AssetAssignments WHERE AssetId = @AssetId AND UserId = @UserId)
        UPDATE dbo.AssetAssignments
        SET [Percent] = @Percent, ShareQuantity = NULL
        WHERE AssetId = @AssetId AND UserId = @UserId;
    ELSE
        INSERT dbo.AssetAssignments (AssetId, UserId, [Percent], ShareQuantity)
        VALUES (@AssetId, @UserId, @Percent, NULL);
END
GO

CREATE OR ALTER PROCEDURE dbo.usp_AssetAssignment_SetShares
    @OwnerUserId    INT,
    @AssetId        INT,
    @UserId         INT,
    @ShareQuantity  DECIMAL(19,6),
    @Percent        DECIMAL(5,2)
AS
BEGIN
    SET NOCOUNT ON;

    IF NOT EXISTS (SELECT 1 FROM dbo.Assets WHERE AssetId = @AssetId AND OwnerUserId = @OwnerUserId)
        RETURN;

    IF @ShareQuantity IS NULL OR @ShareQuantity <= 0
    BEGIN
        DELETE FROM dbo.AssetAssignments WHERE AssetId = @AssetId AND UserId = @UserId;
        RETURN;
    END

    SET @Percent = CASE
        WHEN @Percent < 0 THEN 0
        WHEN @Percent > 100 THEN 100
        ELSE @Percent
    END;

    IF EXISTS (SELECT 1 FROM dbo.AssetAssignments WHERE AssetId = @AssetId AND UserId = @UserId)
        UPDATE dbo.AssetAssignments
        SET ShareQuantity = @ShareQuantity, [Percent] = @Percent
        WHERE AssetId = @AssetId AND UserId = @UserId;
    ELSE
        INSERT dbo.AssetAssignments (AssetId, UserId, [Percent], ShareQuantity)
        VALUES (@AssetId, @UserId, @Percent, @ShareQuantity);
END
GO
