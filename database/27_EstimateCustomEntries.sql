/* =====================================================================
   FinSight — Persisted Annual Estimate custom income / expense entries
   Stores the free-form income and expense lines added on the Annual
   Estimate page so they survive a refresh and can be reused by the
   Retirement What-If page. Owner-scoped, with an optional "for whom"
   assignment mirroring transaction ForKind/ForUserId semantics.
   Run after 26_UserDateOfBirth.sql (any time).
   ===================================================================== */

IF OBJECT_ID('dbo.EstimateCustomEntries') IS NULL
BEGIN
    CREATE TABLE dbo.EstimateCustomEntries
    (
        CustomEntryId INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_EstimateCustomEntries PRIMARY KEY,
        OwnerUserId   INT NOT NULL CONSTRAINT FK_EstimateCustomEntries_Users REFERENCES dbo.Users(UserId),
        IsIncome      BIT NOT NULL,
        Description   NVARCHAR(200) NOT NULL,
        AnnualAmount  DECIMAL(19,4) NOT NULL CONSTRAINT DF_EstimateCustomEntries_AnnualAmount DEFAULT(0),
        -- Priority bucket ordinal for expenses (NULL for income).
        Bucket        TINYINT NULL,
        -- ForKind: 0=None, 1=All, 2=User, 3=Both, 4=Split5050 (matches TransactionForKind).
        ForKind       TINYINT NOT NULL CONSTRAINT DF_EstimateCustomEntries_ForKind DEFAULT(1),
        ForUserId     INT NULL CONSTRAINT FK_EstimateCustomEntries_ForUser REFERENCES dbo.Users(UserId),
        CreatedUtc    DATETIME2(0) NOT NULL CONSTRAINT DF_EstimateCustomEntries_CreatedUtc DEFAULT(SYSUTCDATETIME())
    );
    CREATE INDEX IX_EstimateCustomEntries_Owner ON dbo.EstimateCustomEntries(OwnerUserId);
END
GO

CREATE OR ALTER PROCEDURE dbo.usp_EstimateCustomEntry_GetByOwner
    @OwnerUserId INT
AS
BEGIN
    SET NOCOUNT ON;
    SELECT CustomEntryId, OwnerUserId, IsIncome, Description, AnnualAmount,
           Bucket, ForKind, ForUserId, CreatedUtc
    FROM dbo.EstimateCustomEntries
    WHERE OwnerUserId = @OwnerUserId
    ORDER BY CustomEntryId;
END
GO

CREATE OR ALTER PROCEDURE dbo.usp_EstimateCustomEntry_Upsert
    @CustomEntryId INT = NULL,
    @OwnerUserId   INT,
    @IsIncome      BIT,
    @Description   NVARCHAR(200),
    @AnnualAmount  DECIMAL(19,4),
    @Bucket        TINYINT = NULL,
    @ForKind       TINYINT,
    @ForUserId     INT = NULL
AS
BEGIN
    SET NOCOUNT ON;

    IF @CustomEntryId IS NULL
    BEGIN
        INSERT dbo.EstimateCustomEntries
            (OwnerUserId, IsIncome, Description, AnnualAmount, Bucket, ForKind, ForUserId)
        VALUES
            (@OwnerUserId, @IsIncome, @Description, @AnnualAmount, @Bucket, @ForKind, @ForUserId);
        SELECT CAST(SCOPE_IDENTITY() AS INT) AS CustomEntryId;
    END
    ELSE
    BEGIN
        UPDATE dbo.EstimateCustomEntries
        SET IsIncome     = @IsIncome,
            Description   = @Description,
            AnnualAmount  = @AnnualAmount,
            Bucket        = @Bucket,
            ForKind       = @ForKind,
            ForUserId     = @ForUserId
        WHERE CustomEntryId = @CustomEntryId AND OwnerUserId = @OwnerUserId;
        SELECT @CustomEntryId AS CustomEntryId;
    END
END
GO

CREATE OR ALTER PROCEDURE dbo.usp_EstimateCustomEntry_Delete
    @CustomEntryId INT,
    @OwnerUserId   INT
AS
BEGIN
    SET NOCOUNT ON;
    DELETE FROM dbo.EstimateCustomEntries
    WHERE CustomEntryId = @CustomEntryId AND OwnerUserId = @OwnerUserId;
END
GO
