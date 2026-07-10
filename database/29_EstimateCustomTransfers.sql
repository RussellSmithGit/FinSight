/* =====================================================================
   FinSight — Custom Transfer entries on the Annual Estimate
   Extends dbo.EstimateCustomEntries so a manual line can be a transfer
   (money moving From one person To another, either optionally external).
   A transfer counts as an expense for the From user and income for the
   To user, mirroring real Transfer-type transactions.
   Run after 27_EstimateCustomEntries.sql.
   ===================================================================== */

IF COL_LENGTH('dbo.EstimateCustomEntries', 'IsTransfer') IS NULL
BEGIN
    ALTER TABLE dbo.EstimateCustomEntries
        ADD IsTransfer BIT NOT NULL CONSTRAINT DF_EstimateCustomEntries_IsTransfer DEFAULT(0);
END
GO

IF COL_LENGTH('dbo.EstimateCustomEntries', 'FromUserId') IS NULL
BEGIN
    ALTER TABLE dbo.EstimateCustomEntries
        ADD FromUserId INT NULL CONSTRAINT FK_EstimateCustomEntries_FromUser REFERENCES dbo.Users(UserId);
END
GO

IF COL_LENGTH('dbo.EstimateCustomEntries', 'ToUserId') IS NULL
BEGIN
    ALTER TABLE dbo.EstimateCustomEntries
        ADD ToUserId INT NULL CONSTRAINT FK_EstimateCustomEntries_ToUser REFERENCES dbo.Users(UserId);
END
GO

CREATE OR ALTER PROCEDURE dbo.usp_EstimateCustomEntry_GetByOwner
    @OwnerUserId INT
AS
BEGIN
    SET NOCOUNT ON;
    SELECT CustomEntryId, OwnerUserId, IsIncome, IsTransfer, Description, AnnualAmount,
           Bucket, ForKind, ForUserId, FromUserId, ToUserId, CreatedUtc
    FROM dbo.EstimateCustomEntries
    WHERE OwnerUserId = @OwnerUserId
    ORDER BY CustomEntryId;
END
GO

CREATE OR ALTER PROCEDURE dbo.usp_EstimateCustomEntry_Upsert
    @CustomEntryId INT = NULL,
    @OwnerUserId   INT,
    @IsIncome      BIT,
    @IsTransfer    BIT = 0,
    @Description   NVARCHAR(200),
    @AnnualAmount  DECIMAL(19,4),
    @Bucket        TINYINT = NULL,
    @ForKind       TINYINT,
    @ForUserId     INT = NULL,
    @FromUserId    INT = NULL,
    @ToUserId      INT = NULL
AS
BEGIN
    SET NOCOUNT ON;

    IF @CustomEntryId IS NULL
    BEGIN
        INSERT dbo.EstimateCustomEntries
            (OwnerUserId, IsIncome, IsTransfer, Description, AnnualAmount, Bucket, ForKind, ForUserId, FromUserId, ToUserId)
        VALUES
            (@OwnerUserId, @IsIncome, @IsTransfer, @Description, @AnnualAmount, @Bucket, @ForKind, @ForUserId, @FromUserId, @ToUserId);
        SELECT CAST(SCOPE_IDENTITY() AS INT) AS CustomEntryId;
    END
    ELSE
    BEGIN
        UPDATE dbo.EstimateCustomEntries
        SET IsIncome     = @IsIncome,
            IsTransfer    = @IsTransfer,
            Description   = @Description,
            AnnualAmount  = @AnnualAmount,
            Bucket        = @Bucket,
            ForKind       = @ForKind,
            ForUserId     = @ForUserId,
            FromUserId    = @FromUserId,
            ToUserId      = @ToUserId
        WHERE CustomEntryId = @CustomEntryId AND OwnerUserId = @OwnerUserId;
        SELECT @CustomEntryId AS CustomEntryId;
    END
END
GO
