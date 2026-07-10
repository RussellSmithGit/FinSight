/* =====================================================================
   FinSight — Category hierarchy + richer transaction import
   - Adds dbo.Categories.ParentCategoryId (self-referencing hierarchy).
   - Updates usp_Category_GetByOwner / usp_Category_Upsert for the parent.
   - Extends the bulk-import TVP + procedure so imports can carry the
     PurchaseKind (frequency), ForKind/ForUserId (owner) per row.
   Idempotent / ALTER-based: safe to run against an existing database.
   ===================================================================== */

------------------------------------------------------------------------
-- Category hierarchy column (idempotent)
------------------------------------------------------------------------
IF COL_LENGTH('dbo.Categories', 'ParentCategoryId') IS NULL
    ALTER TABLE dbo.Categories
        ADD ParentCategoryId INT NULL
            CONSTRAINT FK_Categories_Parent REFERENCES dbo.Categories(CategoryId);
GO

------------------------------------------------------------------------
-- Categories for an owner, including the parent name and rolled-up total.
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
           ISNULL(SUM(t.Amount), 0) AS Total
    FROM dbo.Categories c
    LEFT JOIN dbo.Categories p ON p.CategoryId = c.ParentCategoryId
    LEFT JOIN dbo.Transactions t ON t.CategoryId = c.CategoryId
    WHERE c.OwnerUserId = @OwnerUserId
    GROUP BY c.CategoryId, c.OwnerUserId, c.Name, c.Color, c.ParentCategoryId, p.Name
    ORDER BY c.Name;
END
GO

------------------------------------------------------------------------
-- Insert or update a category, including its optional parent. A category
-- can never be its own parent (guards against a trivial cycle).
------------------------------------------------------------------------
IF OBJECT_ID('dbo.usp_Category_Upsert') IS NOT NULL DROP PROCEDURE dbo.usp_Category_Upsert;
GO
CREATE PROCEDURE dbo.usp_Category_Upsert
    @CategoryId       INT = NULL,
    @OwnerUserId      INT,
    @Name             NVARCHAR(100),
    @Color            NVARCHAR(20) = NULL,
    @ParentCategoryId INT = NULL
AS
BEGIN
    SET NOCOUNT ON;

    -- Only accept a parent the user owns; ignore an invalid/foreign parent.
    IF @ParentCategoryId IS NOT NULL
       AND NOT EXISTS (SELECT 1 FROM dbo.Categories
                       WHERE CategoryId = @ParentCategoryId AND OwnerUserId = @OwnerUserId)
        SET @ParentCategoryId = NULL;

    IF @CategoryId IS NULL
    BEGIN
        INSERT dbo.Categories (OwnerUserId, Name, Color, ParentCategoryId)
        VALUES (@OwnerUserId, @Name, @Color, @ParentCategoryId);
        SET @CategoryId = SCOPE_IDENTITY();
    END
    ELSE
    BEGIN
        -- A category cannot be its own parent.
        IF @ParentCategoryId = @CategoryId SET @ParentCategoryId = NULL;

        UPDATE dbo.Categories
        SET Name = @Name, Color = @Color, ParentCategoryId = @ParentCategoryId
        WHERE CategoryId = @CategoryId AND OwnerUserId = @OwnerUserId;
    END

    SELECT @CategoryId AS CategoryId;
END
GO

------------------------------------------------------------------------
-- Bulk-import TVP: recreate to add PurchaseKind / ForKind / ForUserId.
-- (Drop the dependent procedure first so the type can be dropped.)
------------------------------------------------------------------------
IF TYPE_ID('dbo.TransactionImportType') IS NOT NULL AND
   NOT EXISTS (SELECT 1 FROM sys.table_types tt
               JOIN sys.columns c ON c.object_id = tt.type_table_object_id
               WHERE tt.name = 'TransactionImportType' AND c.name = 'PurchaseKind')
BEGIN
    IF OBJECT_ID('dbo.usp_Transaction_BulkImport') IS NOT NULL DROP PROCEDURE dbo.usp_Transaction_BulkImport;
    DROP TYPE dbo.TransactionImportType;
END
GO

IF TYPE_ID('dbo.TransactionImportType') IS NULL
    CREATE TYPE dbo.TransactionImportType AS TABLE
    (
        PostedDate   DATE          NOT NULL,
        Description  NVARCHAR(400) NOT NULL,
        Amount       DECIMAL(19,4) NOT NULL,
        CategoryId   INT           NULL,
        PurchaseKind TINYINT       NOT NULL,
        ForKind      TINYINT       NOT NULL,
        ForUserId    INT           NULL
    );
GO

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
           r.PurchaseKind, r.ForKind, r.ForUserId, @ImportBatchId
    FROM @Rows r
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
