/* =====================================================================
   FinSight — Microsoft stock prices (owner-scoped)
   Stores one MSFT price snapshot per year (e.g., as-of 4/30).
   ===================================================================== */

IF OBJECT_ID('dbo.MicrosoftStockPrices') IS NULL
BEGIN
    CREATE TABLE dbo.MicrosoftStockPrices
    (
        MicrosoftStockPriceId INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_MicrosoftStockPrices PRIMARY KEY,
        OwnerUserId           INT NOT NULL CONSTRAINT FK_MicrosoftStockPrices_Users REFERENCES dbo.Users(UserId),
        [Year]                INT NOT NULL,
        AsOfDate              DATE NOT NULL,
        Price                 DECIMAL(19,4) NOT NULL CONSTRAINT DF_MicrosoftStockPrices_Price DEFAULT(0),
        CreatedUtc            DATETIME2(0) NOT NULL CONSTRAINT DF_MicrosoftStockPrices_CreatedUtc DEFAULT(SYSUTCDATETIME()),
        CONSTRAINT UQ_MicrosoftStockPrices_Owner_Year UNIQUE (OwnerUserId, [Year]),
        CONSTRAINT CK_MicrosoftStockPrices_Year CHECK ([Year] >= 1900 AND [Year] <= 2200),
        CONSTRAINT CK_MicrosoftStockPrices_Price CHECK (Price >= 0)
    );
    CREATE INDEX IX_MicrosoftStockPrices_Owner ON dbo.MicrosoftStockPrices(OwnerUserId, [Year]);
END
GO

CREATE OR ALTER PROCEDURE dbo.usp_MicrosoftStockPrice_GetByOwner
    @OwnerUserId INT
AS
BEGIN
    SET NOCOUNT ON;

    SELECT MicrosoftStockPriceId,
           OwnerUserId,
           [Year],
           AsOfDate,
           Price
    FROM dbo.MicrosoftStockPrices
    WHERE OwnerUserId = @OwnerUserId
    ORDER BY [Year];
END
GO

CREATE OR ALTER PROCEDURE dbo.usp_MicrosoftStockPrice_Upsert
    @MicrosoftStockPriceId INT = NULL,
    @OwnerUserId INT,
    @Year INT,
    @AsOfDate DATE,
    @Price DECIMAL(19,4)
AS
BEGIN
    SET NOCOUNT ON;

    IF @MicrosoftStockPriceId IS NULL
    BEGIN
        DECLARE @ExistingId INT =
            (SELECT TOP 1 MicrosoftStockPriceId
             FROM dbo.MicrosoftStockPrices
             WHERE OwnerUserId = @OwnerUserId AND [Year] = @Year);

        IF @ExistingId IS NULL
        BEGIN
            INSERT dbo.MicrosoftStockPrices (OwnerUserId, [Year], AsOfDate, Price)
            VALUES (@OwnerUserId, @Year, @AsOfDate, @Price);

            SELECT CAST(SCOPE_IDENTITY() AS INT) AS MicrosoftStockPriceId;
        END
        ELSE
        BEGIN
            UPDATE dbo.MicrosoftStockPrices
            SET AsOfDate = @AsOfDate,
                Price = @Price
            WHERE MicrosoftStockPriceId = @ExistingId;

            SELECT @ExistingId AS MicrosoftStockPriceId;
        END
    END
    ELSE
    BEGIN
        UPDATE dbo.MicrosoftStockPrices
        SET [Year] = @Year,
            AsOfDate = @AsOfDate,
            Price = @Price
        WHERE MicrosoftStockPriceId = @MicrosoftStockPriceId
          AND OwnerUserId = @OwnerUserId;

        SELECT @MicrosoftStockPriceId AS MicrosoftStockPriceId;
    END
END
GO

DECLARE @AdminLevelId INT = (SELECT SecurityLevelId FROM dbo.SecurityLevels WHERE Name = 'Administrator');
IF @AdminLevelId IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM dbo.PagePermissions WHERE SecurityLevelId = @AdminLevelId AND PageKey = 'assets.msft-prices')
    INSERT dbo.PagePermissions (SecurityLevelId, PageKey, CanView) VALUES (@AdminLevelId, 'assets.msft-prices', 1);
GO
