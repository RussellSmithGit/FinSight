/* =====================================================================
   FinSight — Category types + per-category default transaction type
   - New dbo.CategoryTypes lookup table (Expense/Income/Transfer/Investment).
   - Adds dbo.Categories.CategoryTypeId (FK) and DefaultPurchaseKind.
   - usp_Category_GetByOwner now also returns the category type, the
     default purchase kind, a transaction count, and a distinct-account
     count.
   - usp_Category_Upsert persists the type + default purchase kind.
   - usp_Transaction_SetCategory inherits the category's default purchase
     kind when the transaction's type is None (0); returns the resulting
     PurchaseKind.
   - usp_Transaction_BulkImport inherits the category default on import.
   Idempotent / ALTER-based: safe to run against an existing database.
   ===================================================================== */

------------------------------------------------------------------------
-- Category type lookup table + seed (idempotent)
------------------------------------------------------------------------
IF OBJECT_ID('dbo.CategoryTypes', 'U') IS NULL
    CREATE TABLE dbo.CategoryTypes
    (
        CategoryTypeId INT IDENTITY(1,1) NOT NULL
            CONSTRAINT PK_CategoryTypes PRIMARY KEY,
        Name           NVARCHAR(50) NOT NULL
            CONSTRAINT UQ_CategoryTypes_Name UNIQUE
    );
GO

INSERT dbo.CategoryTypes (Name)
SELECT v.Name
FROM (VALUES (N'Expense'), (N'Income'), (N'Transfer'), (N'Investment')) AS v(Name)
WHERE NOT EXISTS (SELECT 1 FROM dbo.CategoryTypes t WHERE t.Name = v.Name);
GO

------------------------------------------------------------------------
-- Category columns: type + default purchase kind (idempotent)
------------------------------------------------------------------------
IF COL_LENGTH('dbo.Categories', 'CategoryTypeId') IS NULL
    ALTER TABLE dbo.Categories
        ADD CategoryTypeId INT NULL
            CONSTRAINT FK_Categories_CategoryType REFERENCES dbo.CategoryTypes(CategoryTypeId);
GO

IF COL_LENGTH('dbo.Categories', 'DefaultPurchaseKind') IS NULL
    ALTER TABLE dbo.Categories
        ADD DefaultPurchaseKind TINYINT NULL;
GO

------------------------------------------------------------------------
-- All category types (lookup).
------------------------------------------------------------------------
IF OBJECT_ID('dbo.usp_CategoryType_GetAll') IS NOT NULL DROP PROCEDURE dbo.usp_CategoryType_GetAll;
GO
CREATE PROCEDURE dbo.usp_CategoryType_GetAll
AS
BEGIN
    SET NOCOUNT ON;
    SELECT CategoryTypeId, Name
    FROM dbo.CategoryTypes
    ORDER BY Name;
END
GO

------------------------------------------------------------------------
-- Categories for an owner, including parent, rolled-up total, type,
-- default purchase kind, transaction count and distinct-account count.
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
           ISNULL(SUM(t.Amount), 0) AS Total,
           COUNT(t.TransactionId) AS TransactionCount,
           COUNT(DISTINCT t.AccountId) AS AccountCount
    FROM dbo.Categories c
    LEFT JOIN dbo.Categories p ON p.CategoryId = c.ParentCategoryId
    LEFT JOIN dbo.CategoryTypes ct ON ct.CategoryTypeId = c.CategoryTypeId
    LEFT JOIN dbo.Transactions t ON t.CategoryId = c.CategoryId
    WHERE c.OwnerUserId = @OwnerUserId
    GROUP BY c.CategoryId, c.OwnerUserId, c.Name, c.Color, c.ParentCategoryId, p.Name,
             c.CategoryTypeId, ct.Name, c.DefaultPurchaseKind
    ORDER BY c.Name;
END
GO

------------------------------------------------------------------------
-- Insert or update a category, including parent, type and default kind.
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
    @DefaultPurchaseKind TINYINT = NULL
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

    IF @CategoryId IS NULL
    BEGIN
        INSERT dbo.Categories (OwnerUserId, Name, Color, ParentCategoryId, CategoryTypeId, DefaultPurchaseKind)
        VALUES (@OwnerUserId, @Name, @Color, @ParentCategoryId, @CategoryTypeId, @DefaultPurchaseKind);
        SET @CategoryId = SCOPE_IDENTITY();
    END
    ELSE
    BEGIN
        -- A category cannot be its own parent.
        IF @ParentCategoryId = @CategoryId SET @ParentCategoryId = NULL;

        UPDATE dbo.Categories
        SET Name = @Name, Color = @Color, ParentCategoryId = @ParentCategoryId,
            CategoryTypeId = @CategoryTypeId, DefaultPurchaseKind = @DefaultPurchaseKind
        WHERE CategoryId = @CategoryId AND OwnerUserId = @OwnerUserId;
    END

    SELECT @CategoryId AS CategoryId;
END
GO

------------------------------------------------------------------------
-- Set a transaction's category. When the transaction's type is None (0)
-- and the assigned category has a default purchase kind, inherit it.
-- Returns the resulting PurchaseKind so callers can refresh the row.
------------------------------------------------------------------------
IF OBJECT_ID('dbo.usp_Transaction_SetCategory') IS NOT NULL DROP PROCEDURE dbo.usp_Transaction_SetCategory;
GO
CREATE PROCEDURE dbo.usp_Transaction_SetCategory
    @TransactionId BIGINT,
    @CategoryId INT = NULL,
    @OwnerUserId INT
AS
BEGIN
    SET NOCOUNT ON;

    -- Only allow categorizing transactions in accounts the user owns, and only
    -- with categories the user owns (or clearing the category).
    IF @CategoryId IS NOT NULL
       AND NOT EXISTS (SELECT 1 FROM dbo.Categories WHERE CategoryId = @CategoryId AND OwnerUserId = @OwnerUserId)
    BEGIN
        SELECT t.PurchaseKind
        FROM dbo.Transactions t
        JOIN dbo.Accounts a ON a.AccountId = t.AccountId
        WHERE t.TransactionId = @TransactionId AND a.OwnerUserId = @OwnerUserId;
        RETURN;
    END

    UPDATE t
    SET t.CategoryId = @CategoryId
    FROM dbo.Transactions t
    JOIN dbo.Accounts a ON a.AccountId = t.AccountId
    WHERE t.TransactionId = @TransactionId AND a.OwnerUserId = @OwnerUserId;

    -- Inherit the category's default purchase kind only when the transaction
    -- type is currently None (0) and the category defines a default.
    UPDATE t
    SET t.PurchaseKind = c.DefaultPurchaseKind
    FROM dbo.Transactions t
    JOIN dbo.Accounts a ON a.AccountId = t.AccountId
    JOIN dbo.Categories c ON c.CategoryId = t.CategoryId
    WHERE t.TransactionId = @TransactionId
      AND a.OwnerUserId = @OwnerUserId
      AND t.PurchaseKind = 0
      AND c.DefaultPurchaseKind IS NOT NULL;

    SELECT t.PurchaseKind
    FROM dbo.Transactions t
    JOIN dbo.Accounts a ON a.AccountId = t.AccountId
    WHERE t.TransactionId = @TransactionId AND a.OwnerUserId = @OwnerUserId;
END
GO

------------------------------------------------------------------------
-- Bulk-import: inherit each category's default purchase kind for rows
-- whose type is None (0).
------------------------------------------------------------------------
IF OBJECT_ID('dbo.usp_Transaction_BulkImport') IS NOT NULL DROP PROCEDURE dbo.usp_Transaction_BulkImport;
GO
CREATE PROCEDURE dbo.usp_Transaction_BulkImport
    @AccountId INT,
    @ImportBatchId NVARCHAR(50),
    @Rows dbo.TransactionImportType READONLY
AS
BEGIN
    SET NOCOUNT ON;

    -- Insert only rows that are not exact duplicates of existing transactions
    -- (same account, date, description and amount), so re-importing a file is safe.
    INSERT dbo.Transactions (AccountId, PostedDate, Description, Amount, CategoryId,
                             PurchaseKind, ForKind, ForUserId, ImportBatchId)
    SELECT @AccountId, r.PostedDate, r.Description, r.Amount, r.CategoryId,
           CASE WHEN r.PurchaseKind = 0 AND cat.DefaultPurchaseKind IS NOT NULL
                THEN cat.DefaultPurchaseKind ELSE r.PurchaseKind END,
           r.ForKind, r.ForUserId, @ImportBatchId
    FROM @Rows r
    LEFT JOIN dbo.Categories cat ON cat.CategoryId = r.CategoryId
    WHERE NOT EXISTS (
        SELECT 1 FROM dbo.Transactions t
        WHERE t.AccountId = @AccountId
          AND t.PostedDate = r.PostedDate
          AND t.Description = r.Description
          AND t.Amount = r.Amount
    );

    DECLARE @Inserted INT = @@ROWCOUNT;
    DECLARE @Submitted INT = (SELECT COUNT(*) FROM @Rows);

    SELECT @Inserted AS InsertedCount,
           @Submitted AS SubmittedCount,
           (@Submitted - @Inserted) AS SkippedCount;
END
GO
