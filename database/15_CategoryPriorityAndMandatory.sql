/* =====================================================================
   FinSight — Category Mandatory flag + priority level
   - Adds dbo.Categories.Mandatory (BIT) and PriorityLevel (TINYINT NULL,
     1 Required … 5 Luxury).
   - usp_Category_GetByOwner now also returns Mandatory and PriorityLevel.
   - usp_Category_Upsert persists Mandatory and PriorityLevel.
   Idempotent / ALTER-based: safe to run against an existing database.
   ===================================================================== */

------------------------------------------------------------------------
-- Category columns: mandatory flag + priority level (idempotent)
------------------------------------------------------------------------
IF COL_LENGTH('dbo.Categories', 'Mandatory') IS NULL
    ALTER TABLE dbo.Categories
        ADD Mandatory BIT NOT NULL CONSTRAINT DF_Categories_Mandatory DEFAULT (0);
GO

IF COL_LENGTH('dbo.Categories', 'PriorityLevel') IS NULL
    ALTER TABLE dbo.Categories
        ADD PriorityLevel TINYINT NULL;
GO

------------------------------------------------------------------------
-- Categories for an owner, now including the mandatory flag and priority.
------------------------------------------------------------------------
IF OBJECT_ID('dbo.usp_Category_GetByOwner') IS NOT NULL DROP PROCEDURE dbo.usp_Category_GetByOwner;
GO
CREATE PROCEDURE dbo.usp_Category_GetByOwner
    @OwnerUserId INT
AS
BEGIN
    SET NOCOUNT ON;
    SELECT c.CategoryId, c.OwnerUserId, c.Name, c.Color,
           c.ParentCategoryId, p.Name AS ParentCategoryName,
           c.CategoryTypeId, ct.Name AS CategoryTypeName,
           c.DefaultPurchaseKind,
           c.Mandatory, c.PriorityLevel,
           ISNULL(SUM(t.Amount), 0) AS Total,
           COUNT(t.TransactionId) AS TransactionCount,
           COUNT(DISTINCT t.AccountId) AS AccountCount
    FROM dbo.Categories c
    LEFT JOIN dbo.Categories p ON p.CategoryId = c.ParentCategoryId
    LEFT JOIN dbo.CategoryTypes ct ON ct.CategoryTypeId = c.CategoryTypeId
    LEFT JOIN dbo.Transactions t ON t.CategoryId = c.CategoryId
    WHERE c.OwnerUserId = @OwnerUserId
    GROUP BY c.CategoryId, c.OwnerUserId, c.Name, c.Color, c.ParentCategoryId, p.Name,
             c.CategoryTypeId, ct.Name, c.DefaultPurchaseKind, c.Mandatory, c.PriorityLevel
    ORDER BY c.Name;
END
GO

------------------------------------------------------------------------
-- Insert or update a category, now including mandatory flag and priority.
------------------------------------------------------------------------
IF OBJECT_ID('dbo.usp_Category_Upsert') IS NOT NULL DROP PROCEDURE dbo.usp_Category_Upsert;
GO
CREATE PROCEDURE dbo.usp_Category_Upsert
    @CategoryId          INT = NULL,
    @OwnerUserId         INT,
    @Name                NVARCHAR(100),
    @Color               NVARCHAR(20) = NULL,
    @ParentCategoryId    INT = NULL,
    @CategoryTypeId      INT = NULL,
    @DefaultPurchaseKind TINYINT = NULL,
    @Mandatory           BIT = 0,
    @PriorityLevel       TINYINT = NULL
AS
BEGIN
    SET NOCOUNT ON;

    -- Only accept a parent the user owns; ignore an invalid/foreign parent.
    IF @ParentCategoryId IS NOT NULL
       AND NOT EXISTS (SELECT 1 FROM dbo.Categories
                       WHERE CategoryId = @ParentCategoryId AND OwnerUserId = @OwnerUserId)
        SET @ParentCategoryId = NULL;

    -- Treat a 0 / unknown default as "no default".
    IF @DefaultPurchaseKind = 0 SET @DefaultPurchaseKind = NULL;

    -- Treat a 0 / out-of-range priority as "no priority".
    IF @PriorityLevel = 0 OR @PriorityLevel > 5 SET @PriorityLevel = NULL;

    IF @CategoryId IS NULL
    BEGIN
        INSERT dbo.Categories (OwnerUserId, Name, Color, ParentCategoryId, CategoryTypeId,
                               DefaultPurchaseKind, Mandatory, PriorityLevel)
        VALUES (@OwnerUserId, @Name, @Color, @ParentCategoryId, @CategoryTypeId,
                @DefaultPurchaseKind, @Mandatory, @PriorityLevel);
        SET @CategoryId = SCOPE_IDENTITY();
    END
    ELSE
    BEGIN
        -- A category cannot be its own parent.
        IF @ParentCategoryId = @CategoryId SET @ParentCategoryId = NULL;

        UPDATE dbo.Categories
        SET Name = @Name, Color = @Color, ParentCategoryId = @ParentCategoryId,
            CategoryTypeId = @CategoryTypeId, DefaultPurchaseKind = @DefaultPurchaseKind,
            Mandatory = @Mandatory, PriorityLevel = @PriorityLevel
        WHERE CategoryId = @CategoryId AND OwnerUserId = @OwnerUserId;
    END

    SELECT @CategoryId AS CategoryId;
END
GO
