/* =====================================================================
   FinSight — Category procedures + transaction categorization
   ===================================================================== */

IF OBJECT_ID('dbo.usp_Category_GetByOwner') IS NOT NULL DROP PROCEDURE dbo.usp_Category_GetByOwner;
GO
CREATE PROCEDURE dbo.usp_Category_GetByOwner
    @OwnerUserId INT
AS
BEGIN
    SET NOCOUNT ON;
    SELECT c.CategoryId, c.OwnerUserId, c.Name, c.Color,
           ISNULL(SUM(t.Amount), 0) AS Total
    FROM dbo.Categories c
    LEFT JOIN dbo.Transactions t ON t.CategoryId = c.CategoryId
    WHERE c.OwnerUserId = @OwnerUserId
    GROUP BY c.CategoryId, c.OwnerUserId, c.Name, c.Color
    ORDER BY c.Name;
END
GO

IF OBJECT_ID('dbo.usp_Category_Upsert') IS NOT NULL DROP PROCEDURE dbo.usp_Category_Upsert;
GO
CREATE PROCEDURE dbo.usp_Category_Upsert
    @CategoryId INT = NULL,
    @OwnerUserId INT,
    @Name NVARCHAR(100),
    @Color NVARCHAR(20) = NULL
AS
BEGIN
    SET NOCOUNT ON;

    IF @CategoryId IS NULL
    BEGIN
        INSERT dbo.Categories (OwnerUserId, Name, Color)
        VALUES (@OwnerUserId, @Name, @Color);
        SET @CategoryId = SCOPE_IDENTITY();
    END
    ELSE
    BEGIN
        UPDATE dbo.Categories
        SET Name = @Name, Color = @Color
        WHERE CategoryId = @CategoryId AND OwnerUserId = @OwnerUserId;
    END

    SELECT @CategoryId AS CategoryId;
END
GO

IF OBJECT_ID('dbo.usp_Category_Delete') IS NOT NULL DROP PROCEDURE dbo.usp_Category_Delete;
GO
CREATE PROCEDURE dbo.usp_Category_Delete
    @CategoryId INT,
    @OwnerUserId INT
AS
BEGIN
    SET NOCOUNT ON;

    -- Unassign the category from any transactions first (FK), then delete.
    UPDATE t
    SET t.CategoryId = NULL
    FROM dbo.Transactions t
    JOIN dbo.Accounts a ON a.AccountId = t.AccountId
    WHERE t.CategoryId = @CategoryId AND a.OwnerUserId = @OwnerUserId;

    DELETE FROM dbo.Categories
    WHERE CategoryId = @CategoryId AND OwnerUserId = @OwnerUserId;
END
GO

IF OBJECT_ID('dbo.usp_Transaction_GetByCategory') IS NOT NULL DROP PROCEDURE dbo.usp_Transaction_GetByCategory;
GO
-- All transactions assigned to a given category, across every account the user owns.
CREATE PROCEDURE dbo.usp_Transaction_GetByCategory
    @OwnerUserId INT,
    @CategoryId  INT
AS
BEGIN
    SET NOCOUNT ON;

    SELECT t.TransactionId, t.AccountId, t.PostedDate, t.Description, t.Amount,
           t.CategoryId, c.Name AS CategoryName, a.Name AS AccountName,
           t.PurchaseKind, t.ForKind, t.ForUserId, fu.FullName AS ForUserName,
           t.ImportBatchId, t.CreatedUtc
    FROM dbo.Transactions t
    JOIN dbo.Accounts a ON a.AccountId = t.AccountId AND a.OwnerUserId = @OwnerUserId
    LEFT JOIN dbo.Categories c ON c.CategoryId = t.CategoryId
    LEFT JOIN dbo.Users fu ON fu.UserId = t.ForUserId
    WHERE t.CategoryId = @CategoryId
    ORDER BY t.PostedDate DESC, t.TransactionId DESC;
END
GO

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
        RETURN;
    END

    UPDATE t
    SET t.CategoryId = @CategoryId
    FROM dbo.Transactions t
    JOIN dbo.Accounts a ON a.AccountId = t.AccountId
    WHERE t.TransactionId = @TransactionId AND a.OwnerUserId = @OwnerUserId;
END
GO
