/* =====================================================================
   FinSight — Accounts & transaction import procedures
   Uses a table-valued parameter for efficient bulk insert via ADO.NET
   (SqlDbType.Structured) + ExecuteReaderAsync. No Entity Framework.
   ===================================================================== */

IF TYPE_ID('dbo.TransactionImportType') IS NOT NULL AND
   NOT EXISTS (SELECT 1 FROM sys.table_types tt
               JOIN sys.columns c ON c.object_id = tt.type_table_object_id
               WHERE tt.name = 'TransactionImportType' AND c.name = 'CategoryId')
BEGIN
    -- Older versions of this type lacked CategoryId; drop so it can be recreated.
    -- (Drop dependent procedure first so the type is not referenced.)
    IF OBJECT_ID('dbo.usp_Transaction_BulkImport') IS NOT NULL DROP PROCEDURE dbo.usp_Transaction_BulkImport;
    DROP TYPE dbo.TransactionImportType;
END
GO

IF TYPE_ID('dbo.TransactionImportType') IS NULL
    CREATE TYPE dbo.TransactionImportType AS TABLE
    (
        PostedDate  DATE          NOT NULL,
        Description NVARCHAR(400) NOT NULL,
        Amount      DECIMAL(19,4) NOT NULL,
        CategoryId  INT           NULL
    );
GO

------------------------------------------------------------------------
-- Accounts
------------------------------------------------------------------------

IF OBJECT_ID('dbo.usp_Account_GetByOwner') IS NOT NULL DROP PROCEDURE dbo.usp_Account_GetByOwner;
GO
CREATE PROCEDURE dbo.usp_Account_GetByOwner
    @OwnerUserId INT
AS
BEGIN
    SET NOCOUNT ON;
    SELECT AccountId, OwnerUserId, Name, AccountType, Institution, AccountNumberMasked, CreatedUtc
    FROM dbo.Accounts
    WHERE OwnerUserId = @OwnerUserId
    ORDER BY Name;
END
GO

IF OBJECT_ID('dbo.usp_Account_Create') IS NOT NULL DROP PROCEDURE dbo.usp_Account_Create;
GO
CREATE PROCEDURE dbo.usp_Account_Create
    @OwnerUserId INT,
    @Name NVARCHAR(150),
    @AccountType TINYINT,
    @Institution NVARCHAR(150) = NULL,
    @AccountNumberMasked NVARCHAR(40) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    INSERT dbo.Accounts (OwnerUserId, Name, AccountType, Institution, AccountNumberMasked)
    VALUES (@OwnerUserId, @Name, @AccountType, @Institution, @AccountNumberMasked);

    SELECT CAST(SCOPE_IDENTITY() AS INT) AS AccountId;
END
GO

------------------------------------------------------------------------
-- Transactions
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
    INSERT dbo.Transactions (AccountId, PostedDate, Description, Amount, CategoryId, ImportBatchId)
    SELECT @AccountId, r.PostedDate, r.Description, r.Amount, r.CategoryId, @ImportBatchId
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

IF OBJECT_ID('dbo.usp_Transaction_GetByAccount') IS NOT NULL DROP PROCEDURE dbo.usp_Transaction_GetByAccount;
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
               t.ImportBatchId, t.CreatedUtc
        FROM dbo.Transactions t
        JOIN dbo.Accounts a ON a.AccountId = t.AccountId
        LEFT JOIN dbo.Categories c ON c.CategoryId = t.CategoryId
        LEFT JOIN dbo.Users fu ON fu.UserId = t.ForUserId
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
