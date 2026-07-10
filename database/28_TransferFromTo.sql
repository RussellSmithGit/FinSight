/* =====================================================================
   FinSight — Transfer "from / to" attribution
   - Adds FromUserId / ToUserId to dbo.Transactions (idempotent, ALTER-based).
     These are only meaningful for transactions whose category is typed as
     "Transfer"; a transfer counts as an expense for the From user and income
     for the To user. Either side may be NULL (an external party, e.g. a
     landlord for rent).
   - usp_Transaction_SetTransfer to set the pair per transaction.
   - Redefines usp_Transaction_GetByAccount (superseding 04_*) to also return
     FromUserId / ToUserId and their resolved names.
   - Redefines usp_Report_CategoryForMatrix (superseding 17_*) to also group by
     and return FromUserId / ToUserId so the Annual Estimate and Retirement
     What-If can attribute transfers per person.
   Safe to run against an existing database (no table drops).
   ===================================================================== */

SET NOCOUNT ON;
GO

------------------------------------------------------------------------
-- New transaction columns (idempotent)
------------------------------------------------------------------------
IF COL_LENGTH('dbo.Transactions', 'FromUserId') IS NULL
    ALTER TABLE dbo.Transactions
        ADD FromUserId INT NULL CONSTRAINT FK_Transactions_FromUser REFERENCES dbo.Users(UserId);
GO

IF COL_LENGTH('dbo.Transactions', 'ToUserId') IS NULL
    ALTER TABLE dbo.Transactions
        ADD ToUserId INT NULL CONSTRAINT FK_Transactions_ToUser REFERENCES dbo.Users(UserId);
GO

------------------------------------------------------------------------
-- Set the transfer from/to users for a single transaction the user owns.
-- Either side may be NULL (an external, non-app party).
------------------------------------------------------------------------
IF OBJECT_ID('dbo.usp_Transaction_SetTransfer') IS NOT NULL DROP PROCEDURE dbo.usp_Transaction_SetTransfer;
GO
CREATE PROCEDURE dbo.usp_Transaction_SetTransfer
    @TransactionId BIGINT,
    @FromUserId    INT = NULL,
    @ToUserId      INT = NULL,
    @OwnerUserId   INT
AS
BEGIN
    SET NOCOUNT ON;

    UPDATE t
    SET t.FromUserId = @FromUserId,
        t.ToUserId   = @ToUserId
    FROM dbo.Transactions t
    JOIN dbo.Accounts a ON a.AccountId = t.AccountId
    WHERE t.TransactionId = @TransactionId AND a.OwnerUserId = @OwnerUserId;
END
GO

------------------------------------------------------------------------
-- Report matrix: add FromUserId / ToUserId to the grouping (supersedes 17_*).
------------------------------------------------------------------------
IF OBJECT_ID('dbo.usp_Report_CategoryForMatrix') IS NOT NULL
    DROP PROCEDURE dbo.usp_Report_CategoryForMatrix;
GO
CREATE PROCEDURE dbo.usp_Report_CategoryForMatrix
    @OwnerUserId INT,
    @FromDate    DATE = NULL,
    @ToDate      DATE = NULL
AS
BEGIN
    SET NOCOUNT ON;

    SELECT
        t.CategoryId,
        c.Name AS CategoryName,
        t.ForKind,
        t.ForUserId,
        t.FromUserId,
        t.ToUserId,
        t.PurchaseKind,
        COUNT(*)            AS TxnCount,
        SUM(t.Amount)       AS Amount,
        MIN(t.PostedDate)   AS MinDate,
        MAX(t.PostedDate)   AS MaxDate
    FROM dbo.Transactions t
    JOIN dbo.Accounts a ON a.AccountId = t.AccountId
    LEFT JOIN dbo.Categories c ON c.CategoryId = t.CategoryId
    WHERE a.OwnerUserId = @OwnerUserId
      AND (@FromDate IS NULL OR t.PostedDate >= @FromDate)
      AND (@ToDate   IS NULL OR t.PostedDate <= @ToDate)
    GROUP BY t.CategoryId, c.Name, t.ForKind, t.ForUserId, t.FromUserId, t.ToUserId, t.PurchaseKind;
END
GO

------------------------------------------------------------------------
-- Transactions listing: also return FromUserId / ToUserId + names
-- (supersedes 04_*). The sortable-column whitelist is unchanged.
------------------------------------------------------------------------
IF OBJECT_ID('dbo.usp_Transaction_GetByAccount') IS NOT NULL
    DROP PROCEDURE dbo.usp_Transaction_GetByAccount;
GO
CREATE PROCEDURE dbo.usp_Transaction_GetByAccount
    @AccountId         INT           = NULL,   -- NULL = all accounts owned by @OwnerUserId
    @OwnerUserId       INT           = NULL,   -- required when @AccountId is NULL (owner scope)
    @FromDate          DATE          = NULL,   -- inclusive lower bound on PostedDate
    @ToDate            DATE          = NULL,   -- inclusive upper bound on PostedDate
    @CategoryId        INT           = NULL,   -- filter to a specific category
    @UncategorizedOnly BIT           = 0,      -- when 1, only rows with no category
    @MinAmount         DECIMAL(19,4) = NULL,   -- inclusive lower bound on Amount
    @MaxAmount         DECIMAL(19,4) = NULL,   -- inclusive upper bound on Amount
    @Top               INT           = NULL,   -- optional row cap (NULL = no cap)
    @Sort1Column       NVARCHAR(50)  = NULL, @Sort1Desc BIT = 0,
    @Sort2Column       NVARCHAR(50)  = NULL, @Sort2Desc BIT = 0,
    @Sort3Column       NVARCHAR(50)  = NULL, @Sort3Desc BIT = 0
AS
BEGIN
    SET NOCOUNT ON;

    -- Whitelist of sortable columns -> safe ORDER BY expression. Only these
    -- expressions are ever concatenated into the query, so the dynamic ORDER BY
    -- cannot be used for SQL injection; all filter values are passed as parameters.
    DECLARE @cols TABLE (ColKey NVARCHAR(50) PRIMARY KEY, Expr NVARCHAR(200));
    INSERT @cols (ColKey, Expr) VALUES
        ('PostedDate',  't.PostedDate'),
        ('Description', 't.Description'),
        ('Amount',      't.Amount'),
        ('Category',    'c.Name'),
        ('Account',     'a.Name'),
        ('Type',        't.PurchaseKind'),
        -- "For" displays a label (All/Both/50/50/None) or, for the per-user kind, the
        -- user's full name. Sort by that same effective label so specific users order by
        -- name instead of all collapsing under the single ForKind=User (2) value.
        ('For',         N'CASE t.ForKind WHEN 1 THEN N''All'' WHEN 3 THEN N''Both'' WHEN 4 THEN N''50/50'' WHEN 2 THEN ISNULL(fu.FullName, N''User'') ELSE N''None'' END');

    DECLARE @orderBy NVARCHAR(1200) = N'';
    DECLARE @expr NVARCHAR(200);

    SET @expr = (SELECT Expr FROM @cols WHERE ColKey = @Sort1Column);
    IF @expr IS NOT NULL
        SET @orderBy += @expr + CASE WHEN @Sort1Desc = 1 THEN N' DESC' ELSE N' ASC' END + N', ';

    SET @expr = (SELECT Expr FROM @cols WHERE ColKey = @Sort2Column);
    IF @expr IS NOT NULL
        SET @orderBy += @expr + CASE WHEN @Sort2Desc = 1 THEN N' DESC' ELSE N' ASC' END + N', ';

    SET @expr = (SELECT Expr FROM @cols WHERE ColKey = @Sort3Column);
    IF @expr IS NOT NULL
        SET @orderBy += @expr + CASE WHEN @Sort3Desc = 1 THEN N' DESC' ELSE N' ASC' END + N', ';

    -- Default ordering when no sort columns were supplied; always end with the
    -- unique TransactionId tiebreaker. TransactionId is never user-sortable, so it
    -- can't duplicate a column already in the list (which would be a SQL error).
    IF @orderBy = N''
        SET @orderBy = N't.PostedDate DESC, ';
    SET @orderBy += N't.TransactionId DESC';

    DECLARE @sql NVARCHAR(MAX) = N'
        SELECT ' + CASE WHEN @Top IS NULL THEN N'' ELSE N'TOP (@Top) ' END + N'
               t.TransactionId, t.AccountId, t.PostedDate, t.Description, t.Amount,
               t.CategoryId, c.Name AS CategoryName, a.Name AS AccountName,
               t.PurchaseKind, t.ForKind, t.ForUserId, fu.FullName AS ForUserName,
               t.FromUserId, frm.FullName AS FromUserName,
               t.ToUserId, tou.FullName AS ToUserName,
               t.ImportBatchId, t.CreatedUtc
        FROM dbo.Transactions t
        JOIN dbo.Accounts a ON a.AccountId = t.AccountId
        LEFT JOIN dbo.Categories c ON c.CategoryId = t.CategoryId
        LEFT JOIN dbo.Users fu ON fu.UserId = t.ForUserId
        LEFT JOIN dbo.Users frm ON frm.UserId = t.FromUserId
        LEFT JOIN dbo.Users tou ON tou.UserId = t.ToUserId
        WHERE (@AccountId IS NULL OR t.AccountId = @AccountId)
          AND (@OwnerUserId IS NULL OR a.OwnerUserId = @OwnerUserId)
          AND (@FromDate IS NULL OR t.PostedDate >= @FromDate)
          AND (@ToDate   IS NULL OR t.PostedDate <= @ToDate)
          AND (@UncategorizedOnly = 0 OR t.CategoryId IS NULL)
          AND (@CategoryId IS NULL OR t.CategoryId = @CategoryId)
          AND (@MinAmount IS NULL OR t.Amount >= @MinAmount)
          AND (@MaxAmount IS NULL OR t.Amount <= @MaxAmount)
        ORDER BY ' + @orderBy + N';';

    EXEC sp_executesql @sql,
        N'@AccountId INT, @OwnerUserId INT, @FromDate DATE, @ToDate DATE, @CategoryId INT, @UncategorizedOnly BIT,
          @MinAmount DECIMAL(19,4), @MaxAmount DECIMAL(19,4), @Top INT',
        @AccountId = @AccountId, @OwnerUserId = @OwnerUserId, @FromDate = @FromDate, @ToDate = @ToDate, @CategoryId = @CategoryId,
        @UncategorizedOnly = @UncategorizedOnly, @MinAmount = @MinAmount, @MaxAmount = @MaxAmount, @Top = @Top;
END
GO

------------------------------------------------------------------------
-- Drill-down listings that share the same C# row mapper must also return
-- FromUserId / ToUserId + names (supersede 05_* and 18_*).
------------------------------------------------------------------------
IF OBJECT_ID('dbo.usp_Transaction_GetByCategory') IS NOT NULL DROP PROCEDURE dbo.usp_Transaction_GetByCategory;
GO
CREATE PROCEDURE dbo.usp_Transaction_GetByCategory
    @OwnerUserId INT,
    @CategoryId  INT
AS
BEGIN
    SET NOCOUNT ON;

    SELECT t.TransactionId, t.AccountId, t.PostedDate, t.Description, t.Amount,
           t.CategoryId, c.Name AS CategoryName, a.Name AS AccountName,
           t.PurchaseKind, t.ForKind, t.ForUserId, fu.FullName AS ForUserName,
           t.FromUserId, frm.FullName AS FromUserName,
           t.ToUserId, tou.FullName AS ToUserName,
           t.ImportBatchId, t.CreatedUtc
    FROM dbo.Transactions t
    JOIN dbo.Accounts a ON a.AccountId = t.AccountId AND a.OwnerUserId = @OwnerUserId
    LEFT JOIN dbo.Categories c ON c.CategoryId = t.CategoryId
    LEFT JOIN dbo.Users fu ON fu.UserId = t.ForUserId
    LEFT JOIN dbo.Users frm ON frm.UserId = t.FromUserId
    LEFT JOIN dbo.Users tou ON tou.UserId = t.ToUserId
    WHERE t.CategoryId = @CategoryId
    ORDER BY t.PostedDate DESC, t.TransactionId DESC;
END
GO

IF OBJECT_ID('dbo.usp_Transaction_GetByForUser') IS NOT NULL DROP PROCEDURE dbo.usp_Transaction_GetByForUser;
GO
CREATE PROCEDURE dbo.usp_Transaction_GetByForUser
    @ForUserId INT
AS
BEGIN
    SET NOCOUNT ON;

    SELECT t.TransactionId, t.AccountId, t.PostedDate, t.Description, t.Amount,
           t.CategoryId, c.Name AS CategoryName, a.Name AS AccountName,
           t.PurchaseKind, t.ForKind, t.ForUserId, fu.FullName AS ForUserName,
           t.FromUserId, frm.FullName AS FromUserName,
           t.ToUserId, tou.FullName AS ToUserName,
           t.ImportBatchId, t.CreatedUtc
    FROM dbo.Transactions t
    JOIN dbo.Accounts a ON a.AccountId = t.AccountId
    LEFT JOIN dbo.Categories c ON c.CategoryId = t.CategoryId
    LEFT JOIN dbo.Users fu ON fu.UserId = t.ForUserId
    LEFT JOIN dbo.Users frm ON frm.UserId = t.FromUserId
    LEFT JOIN dbo.Users tou ON tou.UserId = t.ToUserId
    WHERE t.ForUserId = @ForUserId
    ORDER BY t.PostedDate DESC, t.TransactionId DESC;
END
GO

