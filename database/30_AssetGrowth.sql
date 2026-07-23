/* =====================================================================
   FinSight — Asset Growth tracking
   Stores owner-scoped yearly performance inputs per asset so users can
   track contributions, market change, dividends, and ending balances.
   Also grants Administrator access to the new assets.growth page.
   ===================================================================== */

IF OBJECT_ID('dbo.AssetGrowthEntries') IS NULL
BEGIN
    CREATE TABLE dbo.AssetGrowthEntries
    (
        AssetGrowthEntryId    INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_AssetGrowthEntries PRIMARY KEY,
        AssetId               INT NOT NULL CONSTRAINT FK_AssetGrowthEntries_Assets REFERENCES dbo.Assets(AssetId),
        [Year]                INT NOT NULL,
        StartingBalance       DECIMAL(19,4) NOT NULL CONSTRAINT DF_AssetGrowthEntries_StartingBalance DEFAULT(0),
        MyContribution        DECIMAL(19,4) NOT NULL CONSTRAINT DF_AssetGrowthEntries_MyContribution DEFAULT(0),
        EmployerContribution  DECIMAL(19,4) NOT NULL CONSTRAINT DF_AssetGrowthEntries_EmployerContribution DEFAULT(0),
        ChangeInValue         DECIMAL(19,4) NOT NULL CONSTRAINT DF_AssetGrowthEntries_ChangeInValue DEFAULT(0),
        Dividends             DECIMAL(19,4) NOT NULL CONSTRAINT DF_AssetGrowthEntries_Dividends DEFAULT(0),
        CreatedUtc            DATETIME2(0) NOT NULL CONSTRAINT DF_AssetGrowthEntries_CreatedUtc DEFAULT(SYSUTCDATETIME()),
        CONSTRAINT UQ_AssetGrowthEntries_Asset_Year UNIQUE (AssetId, [Year]),
        CONSTRAINT CK_AssetGrowthEntries_Year CHECK ([Year] >= 1900 AND [Year] <= 2200)
    );
    CREATE INDEX IX_AssetGrowthEntries_Asset ON dbo.AssetGrowthEntries(AssetId, [Year]);
END
GO

CREATE OR ALTER PROCEDURE dbo.usp_AssetGrowth_GetByAsset
    @OwnerUserId INT,
    @AssetId INT
AS
BEGIN
    SET NOCOUNT ON;

    SELECT g.AssetGrowthEntryId,
           g.AssetId,
           a.OwnerUserId,
           g.[Year],
           g.StartingBalance,
           g.MyContribution,
           g.EmployerContribution,
           g.ChangeInValue,
           g.Dividends
    FROM dbo.AssetGrowthEntries g
    JOIN dbo.Assets a ON a.AssetId = g.AssetId
    WHERE a.OwnerUserId = @OwnerUserId
      AND g.AssetId = @AssetId
    ORDER BY g.[Year];
END
GO

CREATE OR ALTER PROCEDURE dbo.usp_AssetGrowth_Upsert
    @AssetGrowthEntryId INT = NULL,
    @OwnerUserId INT,
    @AssetId INT,
    @Year INT,
    @StartingBalance DECIMAL(19,4),
    @MyContribution DECIMAL(19,4),
    @EmployerContribution DECIMAL(19,4),
    @ChangeInValue DECIMAL(19,4),
    @Dividends DECIMAL(19,4)
AS
BEGIN
    SET NOCOUNT ON;

    IF NOT EXISTS (SELECT 1 FROM dbo.Assets WHERE AssetId = @AssetId AND OwnerUserId = @OwnerUserId)
    BEGIN
        SELECT CAST(0 AS INT) AS AssetGrowthEntryId;
        RETURN;
    END

    IF @AssetGrowthEntryId IS NULL
    BEGIN
        DECLARE @ExistingId INT =
            (SELECT TOP 1 AssetGrowthEntryId FROM dbo.AssetGrowthEntries WHERE AssetId = @AssetId AND [Year] = @Year);

        IF @ExistingId IS NULL
        BEGIN
            INSERT dbo.AssetGrowthEntries
                (AssetId, [Year], StartingBalance, MyContribution, EmployerContribution, ChangeInValue, Dividends)
            VALUES
                (@AssetId, @Year, @StartingBalance, @MyContribution, @EmployerContribution, @ChangeInValue, @Dividends);

            SELECT CAST(SCOPE_IDENTITY() AS INT) AS AssetGrowthEntryId;
        END
        ELSE
        BEGIN
            UPDATE dbo.AssetGrowthEntries
            SET StartingBalance = @StartingBalance,
                MyContribution = @MyContribution,
                EmployerContribution = @EmployerContribution,
                ChangeInValue = @ChangeInValue,
                Dividends = @Dividends
            WHERE AssetGrowthEntryId = @ExistingId;

            SELECT @ExistingId AS AssetGrowthEntryId;
        END
    END
    ELSE
    BEGIN
        UPDATE g
        SET g.[Year] = @Year,
            g.StartingBalance = @StartingBalance,
            g.MyContribution = @MyContribution,
            g.EmployerContribution = @EmployerContribution,
            g.ChangeInValue = @ChangeInValue,
            g.Dividends = @Dividends
        FROM dbo.AssetGrowthEntries g
        JOIN dbo.Assets a ON a.AssetId = g.AssetId
        WHERE g.AssetGrowthEntryId = @AssetGrowthEntryId
          AND g.AssetId = @AssetId
          AND a.OwnerUserId = @OwnerUserId;

        SELECT @AssetGrowthEntryId AS AssetGrowthEntryId;
    END
END
GO

CREATE OR ALTER PROCEDURE dbo.usp_AssetGrowth_Delete
    @AssetGrowthEntryId INT,
    @OwnerUserId INT
AS
BEGIN
    SET NOCOUNT ON;

    DELETE g
    FROM dbo.AssetGrowthEntries g
    JOIN dbo.Assets a ON a.AssetId = g.AssetId
    WHERE g.AssetGrowthEntryId = @AssetGrowthEntryId
      AND a.OwnerUserId = @OwnerUserId;

    SELECT CAST(CASE WHEN @@ROWCOUNT > 0 THEN 1 ELSE 0 END AS BIT) AS Deleted;
END
GO

DECLARE @AdminLevelId INT = (SELECT SecurityLevelId FROM dbo.SecurityLevels WHERE Name = 'Administrator');
IF @AdminLevelId IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM dbo.PagePermissions WHERE SecurityLevelId = @AdminLevelId AND PageKey = 'assets.growth')
    INSERT dbo.PagePermissions (SecurityLevelId, PageKey, CanView) VALUES (@AdminLevelId, 'assets.growth', 1);
GO
