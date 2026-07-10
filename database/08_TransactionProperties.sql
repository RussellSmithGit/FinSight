/* =====================================================================
   FinSight — Transaction property columns + user creation
   - Adds PurchaseKind / ForKind / ForUserId to dbo.Transactions (idempotent,
     ALTER-based so existing data is preserved).
   - Procedures to set those properties per transaction.
   - usp_User_Create to add new users from the admin UI.
   - Grants the Administrator level access to the new admin.users page.
   Safe to run against an existing database (no table drops).
   ===================================================================== */

------------------------------------------------------------------------
-- New transaction columns (idempotent)
------------------------------------------------------------------------
IF COL_LENGTH('dbo.Transactions', 'PurchaseKind') IS NULL
    ALTER TABLE dbo.Transactions
        ADD PurchaseKind TINYINT NOT NULL CONSTRAINT DF_Transactions_PurchaseKind DEFAULT(2);  -- 2=Regular
GO

IF COL_LENGTH('dbo.Transactions', 'ForKind') IS NULL
    ALTER TABLE dbo.Transactions
        ADD ForKind TINYINT NOT NULL CONSTRAINT DF_Transactions_ForKind DEFAULT(0);            -- 0=None
GO

IF COL_LENGTH('dbo.Transactions', 'ForUserId') IS NULL
    ALTER TABLE dbo.Transactions
        ADD ForUserId INT NULL CONSTRAINT FK_Transactions_ForUser REFERENCES dbo.Users(UserId);
GO

------------------------------------------------------------------------
-- Set the purchase kind for a single transaction the user owns.
------------------------------------------------------------------------
IF OBJECT_ID('dbo.usp_Transaction_SetPurchaseKind') IS NOT NULL DROP PROCEDURE dbo.usp_Transaction_SetPurchaseKind;
GO
CREATE PROCEDURE dbo.usp_Transaction_SetPurchaseKind
    @TransactionId BIGINT,
    @PurchaseKind  TINYINT,
    @OwnerUserId   INT
AS
BEGIN
    SET NOCOUNT ON;

    UPDATE t
    SET t.PurchaseKind = @PurchaseKind
    FROM dbo.Transactions t
    JOIN dbo.Accounts a ON a.AccountId = t.AccountId
    WHERE t.TransactionId = @TransactionId AND a.OwnerUserId = @OwnerUserId;
END
GO

------------------------------------------------------------------------
-- Set who a transaction is for. @ForKind: 0=None, 1=All, 2=Specific user.
-- @ForUserId is only stored when @ForKind = 2 (otherwise cleared to NULL).
------------------------------------------------------------------------
IF OBJECT_ID('dbo.usp_Transaction_SetForWhom') IS NOT NULL DROP PROCEDURE dbo.usp_Transaction_SetForWhom;
GO
CREATE PROCEDURE dbo.usp_Transaction_SetForWhom
    @TransactionId BIGINT,
    @ForKind       TINYINT,
    @ForUserId     INT = NULL,
    @OwnerUserId   INT
AS
BEGIN
    SET NOCOUNT ON;

    IF @ForKind <> 2 SET @ForUserId = NULL;

    UPDATE t
    SET t.ForKind   = @ForKind,
        t.ForUserId = @ForUserId
    FROM dbo.Transactions t
    JOIN dbo.Accounts a ON a.AccountId = t.AccountId
    WHERE t.TransactionId = @TransactionId AND a.OwnerUserId = @OwnerUserId;
END
GO

------------------------------------------------------------------------
-- Create a new user with credentials and an optional security level.
-- Returns the new UserId (or an existing one when the name is taken).
------------------------------------------------------------------------
IF OBJECT_ID('dbo.usp_User_Create') IS NOT NULL DROP PROCEDURE dbo.usp_User_Create;
GO
CREATE PROCEDURE dbo.usp_User_Create
    @UserName        NVARCHAR(100),
    @FullName        NVARCHAR(200),
    @Email           NVARCHAR(256),
    @Password        NVARCHAR(256),
    @SecurityLevelId INT = NULL
AS
BEGIN
    SET NOCOUNT ON;

    IF EXISTS (SELECT 1 FROM dbo.Users WHERE UserName = @UserName)
    BEGIN
        SELECT CAST(NULL AS INT) AS UserId, CAST(0 AS BIT) AS Created;
        RETURN;
    END

    INSERT dbo.Users (UserName, FullName, Email) VALUES (@UserName, @FullName, @Email);
    DECLARE @UserId INT = SCOPE_IDENTITY();

    INSERT dbo.UserCredentials (UserId, PasswordHash) VALUES (@UserId, 0x00);
    EXEC dbo.usp_User_SetPassword @UserId = @UserId, @NewPassword = @Password;

    IF @SecurityLevelId IS NOT NULL
       AND EXISTS (SELECT 1 FROM dbo.SecurityLevels WHERE SecurityLevelId = @SecurityLevelId)
        INSERT dbo.UserSecurityLevels (UserId, SecurityLevelId) VALUES (@UserId, @SecurityLevelId);

    SELECT @UserId AS UserId, CAST(1 AS BIT) AS Created;
END
GO

------------------------------------------------------------------------
-- Grant the Administrator level access to the user-management page.
------------------------------------------------------------------------
DECLARE @AdminLevelId INT = (SELECT SecurityLevelId FROM dbo.SecurityLevels WHERE Name = 'Administrator');
IF @AdminLevelId IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM dbo.PagePermissions WHERE SecurityLevelId = @AdminLevelId AND PageKey = 'admin.users')
    INSERT dbo.PagePermissions (SecurityLevelId, PageKey, CanView) VALUES (@AdminLevelId, 'admin.users', 1);
GO
