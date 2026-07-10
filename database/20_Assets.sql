/* =====================================================================
   FinSight — Assets, asset types, and asset division (ownership split)
   - AssetTypes: dynamic, owner-scoped classification (High Yield Savings,
     401k, Stock, Physical, …). Seeded per owner on first use.
   - Assets: a named holding with a liquid/physical flag, a dollar value,
     and the date that value was determined.
   - AssetAssignments: divides an asset's value across users by percentage
     (100% to one user, or a split).
   Run after 19_Passkeys.sql.
   ===================================================================== */

IF OBJECT_ID('dbo.AssetTypes') IS NULL
BEGIN
    CREATE TABLE dbo.AssetTypes
    (
        AssetTypeId     INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_AssetTypes PRIMARY KEY,
        OwnerUserId     INT NOT NULL CONSTRAINT FK_AssetTypes_Users REFERENCES dbo.Users(UserId),
        Name            NVARCHAR(100) NOT NULL,
        IsLiquidDefault BIT NOT NULL CONSTRAINT DF_AssetTypes_IsLiquidDefault DEFAULT(1),
        CONSTRAINT UQ_AssetTypes UNIQUE (OwnerUserId, Name)
    );
END
GO

IF OBJECT_ID('dbo.Assets') IS NULL
BEGIN
    CREATE TABLE dbo.Assets
    (
        AssetId     INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Assets PRIMARY KEY,
        OwnerUserId INT NOT NULL CONSTRAINT FK_Assets_Users REFERENCES dbo.Users(UserId),
        AssetTypeId INT NULL CONSTRAINT FK_Assets_AssetTypes REFERENCES dbo.AssetTypes(AssetTypeId),
        Name        NVARCHAR(150) NOT NULL,
        Description NVARCHAR(400) NULL,
        IsLiquid    BIT NOT NULL CONSTRAINT DF_Assets_IsLiquid DEFAULT(1),
        Value       DECIMAL(19,4) NOT NULL CONSTRAINT DF_Assets_Value DEFAULT(0),
        ValueAsOf   DATE NULL,
        CreatedUtc  DATETIME2(0) NOT NULL CONSTRAINT DF_Assets_CreatedUtc DEFAULT(SYSUTCDATETIME())
    );
    CREATE INDEX IX_Assets_Owner ON dbo.Assets(OwnerUserId);
END
GO

IF OBJECT_ID('dbo.AssetAssignments') IS NULL
BEGIN
    CREATE TABLE dbo.AssetAssignments
    (
        AssetAssignmentId INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_AssetAssignments PRIMARY KEY,
        AssetId           INT NOT NULL CONSTRAINT FK_AssetAssignments_Assets REFERENCES dbo.Assets(AssetId),
        UserId            INT NOT NULL CONSTRAINT FK_AssetAssignments_Users REFERENCES dbo.Users(UserId),
        [Percent]         DECIMAL(5,2) NOT NULL CONSTRAINT DF_AssetAssignments_Percent DEFAULT(0),
        CreatedUtc        DATETIME2(0) NOT NULL CONSTRAINT DF_AssetAssignments_CreatedUtc DEFAULT(SYSUTCDATETIME()),
        CONSTRAINT UQ_AssetAssignments UNIQUE (AssetId, UserId),
        CONSTRAINT CK_AssetAssignments_Percent CHECK ([Percent] >= 0 AND [Percent] <= 100)
    );
END
GO

/* ---------------------- Asset type procedures ---------------------- */

CREATE OR ALTER PROCEDURE dbo.usp_AssetType_GetByOwner
    @OwnerUserId INT
AS
BEGIN
    SET NOCOUNT ON;
    SELECT AssetTypeId, OwnerUserId, Name, IsLiquidDefault
    FROM dbo.AssetTypes
    WHERE OwnerUserId = @OwnerUserId
    ORDER BY Name;
END
GO

-- Seeds the starter asset types for an owner that has none yet.
CREATE OR ALTER PROCEDURE dbo.usp_AssetType_EnsureDefaults
    @OwnerUserId INT
AS
BEGIN
    SET NOCOUNT ON;
    IF NOT EXISTS (SELECT 1 FROM dbo.AssetTypes WHERE OwnerUserId = @OwnerUserId)
    BEGIN
        INSERT dbo.AssetTypes (OwnerUserId, Name, IsLiquidDefault) VALUES
            (@OwnerUserId, N'High Yield Savings', 1),
            (@OwnerUserId, N'401k',               1),
            (@OwnerUserId, N'Stock',              1),
            (@OwnerUserId, N'Physical',           0);
    END
END
GO

CREATE OR ALTER PROCEDURE dbo.usp_AssetType_Upsert
    @AssetTypeId     INT = NULL,
    @OwnerUserId     INT,
    @Name            NVARCHAR(100),
    @IsLiquidDefault BIT
AS
BEGIN
    SET NOCOUNT ON;

    IF @AssetTypeId IS NULL
    BEGIN
        INSERT dbo.AssetTypes (OwnerUserId, Name, IsLiquidDefault)
        VALUES (@OwnerUserId, @Name, @IsLiquidDefault);
        SELECT CAST(SCOPE_IDENTITY() AS INT) AS AssetTypeId;
    END
    ELSE
    BEGIN
        UPDATE dbo.AssetTypes
        SET Name = @Name, IsLiquidDefault = @IsLiquidDefault
        WHERE AssetTypeId = @AssetTypeId AND OwnerUserId = @OwnerUserId;
        SELECT @AssetTypeId AS AssetTypeId;
    END
END
GO

CREATE OR ALTER PROCEDURE dbo.usp_AssetType_Delete
    @AssetTypeId INT,
    @OwnerUserId INT
AS
BEGIN
    SET NOCOUNT ON;

    IF EXISTS (SELECT 1 FROM dbo.Assets WHERE AssetTypeId = @AssetTypeId)
    BEGIN
        SELECT CAST(0 AS BIT) AS Deleted, CAST(N'InUse' AS NVARCHAR(20)) AS Status;
        RETURN;
    END

    DELETE FROM dbo.AssetTypes WHERE AssetTypeId = @AssetTypeId AND OwnerUserId = @OwnerUserId;
    SELECT CAST(CASE WHEN @@ROWCOUNT > 0 THEN 1 ELSE 0 END AS BIT) AS Deleted,
           CAST(N'Deleted' AS NVARCHAR(20)) AS Status;
END
GO

/* ------------------------- Asset procedures ------------------------ */

CREATE OR ALTER PROCEDURE dbo.usp_Asset_GetByOwner
    @OwnerUserId INT
AS
BEGIN
    SET NOCOUNT ON;
    SELECT a.AssetId, a.OwnerUserId, a.AssetTypeId, at.Name AS AssetTypeName,
           a.Name, a.Description, a.IsLiquid, a.Value, a.ValueAsOf, a.CreatedUtc
    FROM dbo.Assets a
    LEFT JOIN dbo.AssetTypes at ON at.AssetTypeId = a.AssetTypeId
    WHERE a.OwnerUserId = @OwnerUserId
    ORDER BY a.Name;
END
GO

CREATE OR ALTER PROCEDURE dbo.usp_Asset_Upsert
    @AssetId     INT = NULL,
    @OwnerUserId INT,
    @AssetTypeId INT = NULL,
    @Name        NVARCHAR(150),
    @Description NVARCHAR(400) = NULL,
    @IsLiquid    BIT,
    @Value       DECIMAL(19,4),
    @ValueAsOf   DATE = NULL
AS
BEGIN
    SET NOCOUNT ON;

    IF @AssetId IS NULL
    BEGIN
        INSERT dbo.Assets (OwnerUserId, AssetTypeId, Name, Description, IsLiquid, Value, ValueAsOf)
        VALUES (@OwnerUserId, @AssetTypeId, @Name, @Description, @IsLiquid, @Value, @ValueAsOf);
        SELECT CAST(SCOPE_IDENTITY() AS INT) AS AssetId;
    END
    ELSE
    BEGIN
        UPDATE dbo.Assets
        SET AssetTypeId = @AssetTypeId,
            Name        = @Name,
            Description = @Description,
            IsLiquid    = @IsLiquid,
            Value       = @Value,
            ValueAsOf   = @ValueAsOf
        WHERE AssetId = @AssetId AND OwnerUserId = @OwnerUserId;
        SELECT @AssetId AS AssetId;
    END
END
GO

CREATE OR ALTER PROCEDURE dbo.usp_Asset_Delete
    @AssetId     INT,
    @OwnerUserId INT
AS
BEGIN
    SET NOCOUNT ON;
    IF NOT EXISTS (SELECT 1 FROM dbo.Assets WHERE AssetId = @AssetId AND OwnerUserId = @OwnerUserId)
    BEGIN
        SELECT CAST(0 AS BIT) AS Deleted;
        RETURN;
    END

    BEGIN TRY
        BEGIN TRAN;
        DELETE FROM dbo.AssetAssignments WHERE AssetId = @AssetId;
        DELETE FROM dbo.Assets WHERE AssetId = @AssetId AND OwnerUserId = @OwnerUserId;
        COMMIT;
        SELECT CAST(1 AS BIT) AS Deleted;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK;
        SELECT CAST(0 AS BIT) AS Deleted;
    END CATCH
END
GO

/* ------------------- Asset assignment procedures ------------------- */

CREATE OR ALTER PROCEDURE dbo.usp_AssetAssignment_GetByOwner
    @OwnerUserId INT
AS
BEGIN
    SET NOCOUNT ON;
    SELECT aa.AssetAssignmentId, aa.AssetId, aa.UserId, u.FullName AS UserName, aa.[Percent]
    FROM dbo.AssetAssignments aa
    JOIN dbo.Assets a ON a.AssetId = aa.AssetId
    JOIN dbo.Users u  ON u.UserId  = aa.UserId
    WHERE a.OwnerUserId = @OwnerUserId
    ORDER BY aa.AssetId, u.FullName;
END
GO

-- Sets (or clears) one user's percentage share of an asset. A percentage of
-- zero removes the assignment. The asset must belong to @OwnerUserId.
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
        UPDATE dbo.AssetAssignments SET [Percent] = @Percent WHERE AssetId = @AssetId AND UserId = @UserId;
    ELSE
        INSERT dbo.AssetAssignments (AssetId, UserId, [Percent]) VALUES (@AssetId, @UserId, @Percent);
END
GO
