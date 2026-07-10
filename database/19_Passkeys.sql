/* =====================================================================
   FinSight — Passkey (WebAuthn / FIDO2) credential storage
   Adds a dedicated table that supports MULTIPLE passkeys per user
   (the placeholder Passkey* columns on UserCredentials only held one).
   Run after 18_UserDeleteAndForTransactions.sql.
   ===================================================================== */

IF OBJECT_ID('dbo.UserPasskeys') IS NULL
BEGIN
    CREATE TABLE dbo.UserPasskeys
    (
        PasskeyId     INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_UserPasskeys PRIMARY KEY,
        UserId        INT NOT NULL CONSTRAINT FK_UserPasskeys_Users REFERENCES dbo.Users(UserId),
        CredentialId  VARBINARY(1024) NOT NULL CONSTRAINT UQ_UserPasskeys_CredentialId UNIQUE,
        PublicKey     VARBINARY(MAX) NOT NULL,
        UserHandle    VARBINARY(64) NOT NULL,
        SignCount     BIGINT NOT NULL CONSTRAINT DF_UserPasskeys_SignCount DEFAULT(0),
        AaGuid        UNIQUEIDENTIFIER NULL,
        Transports    NVARCHAR(200) NULL,
        DisplayName   NVARCHAR(100) NULL,
        CreatedUtc    DATETIME2(0) NOT NULL CONSTRAINT DF_UserPasskeys_CreatedUtc DEFAULT(SYSUTCDATETIME()),
        LastUsedUtc   DATETIME2(0) NULL
    );

    CREATE INDEX IX_UserPasskeys_UserId ON dbo.UserPasskeys(UserId);
END
GO

CREATE OR ALTER PROCEDURE dbo.usp_Passkey_Add
    @UserId       INT,
    @CredentialId VARBINARY(1024),
    @PublicKey    VARBINARY(MAX),
    @UserHandle   VARBINARY(64),
    @SignCount    BIGINT,
    @AaGuid       UNIQUEIDENTIFIER = NULL,
    @Transports   NVARCHAR(200) = NULL,
    @DisplayName  NVARCHAR(100) = NULL
AS
BEGIN
    SET NOCOUNT ON;

    INSERT INTO dbo.UserPasskeys (UserId, CredentialId, PublicKey, UserHandle, SignCount, AaGuid, Transports, DisplayName)
    VALUES (@UserId, @CredentialId, @PublicKey, @UserHandle, @SignCount, @AaGuid, @Transports, @DisplayName);

    SELECT CAST(SCOPE_IDENTITY() AS INT) AS PasskeyId;
END
GO

CREATE OR ALTER PROCEDURE dbo.usp_Passkey_GetByUser
    @UserId INT
AS
BEGIN
    SET NOCOUNT ON;

    SELECT PasskeyId, UserId, CredentialId, PublicKey, UserHandle, SignCount,
           AaGuid, Transports, DisplayName, CreatedUtc, LastUsedUtc
    FROM dbo.UserPasskeys
    WHERE UserId = @UserId
    ORDER BY CreatedUtc DESC;
END
GO

CREATE OR ALTER PROCEDURE dbo.usp_Passkey_GetByCredentialId
    @CredentialId VARBINARY(1024)
AS
BEGIN
    SET NOCOUNT ON;

    SELECT PasskeyId, UserId, CredentialId, PublicKey, UserHandle, SignCount,
           AaGuid, Transports, DisplayName, CreatedUtc, LastUsedUtc
    FROM dbo.UserPasskeys
    WHERE CredentialId = @CredentialId;
END
GO

-- Returns the stable per-user handle (any existing credential's handle) so that
-- additional passkeys for the same user reuse the same WebAuthn user.id.
CREATE OR ALTER PROCEDURE dbo.usp_Passkey_GetUserHandle
    @UserId INT
AS
BEGIN
    SET NOCOUNT ON;

    SELECT TOP (1) UserHandle
    FROM dbo.UserPasskeys
    WHERE UserId = @UserId
    ORDER BY PasskeyId;
END
GO

CREATE OR ALTER PROCEDURE dbo.usp_Passkey_UpdateSignCount
    @CredentialId VARBINARY(1024),
    @SignCount    BIGINT
AS
BEGIN
    SET NOCOUNT ON;

    UPDATE dbo.UserPasskeys
    SET SignCount = @SignCount,
        LastUsedUtc = SYSUTCDATETIME()
    WHERE CredentialId = @CredentialId;
END
GO

CREATE OR ALTER PROCEDURE dbo.usp_Passkey_Delete
    @PasskeyId INT,
    @UserId    INT
AS
BEGIN
    SET NOCOUNT ON;

    DELETE FROM dbo.UserPasskeys
    WHERE PasskeyId = @PasskeyId AND UserId = @UserId;

    SELECT CAST(CASE WHEN @@ROWCOUNT > 0 THEN 1 ELSE 0 END AS BIT) AS Deleted;
END
GO

/* Patch user deletion so it also removes the user's passkeys (this table did
   not exist when usp_User_Delete was first written; the FK would otherwise
   block the delete). */
CREATE OR ALTER PROCEDURE dbo.usp_User_Delete
    @UserId INT
AS
BEGIN
    SET NOCOUNT ON;

    IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE UserId = @UserId)
    BEGIN
        SELECT CAST(N'NotFound' AS NVARCHAR(20)) AS Status;
        RETURN;
    END

    IF EXISTS (SELECT 1 FROM dbo.Accounts   WHERE OwnerUserId = @UserId)
       OR EXISTS (SELECT 1 FROM dbo.Categories WHERE OwnerUserId = @UserId)
    BEGIN
        SELECT CAST(N'OwnsData' AS NVARCHAR(20)) AS Status;
        RETURN;
    END

    BEGIN TRY
        BEGIN TRAN;

        UPDATE dbo.Transactions
            SET ForUserId = NULL, ForKind = 0
            WHERE ForUserId = @UserId;

        DELETE FROM dbo.UserPasskeys        WHERE UserId = @UserId;
        DELETE FROM dbo.UserSecurityLevels  WHERE UserId = @UserId;
        DELETE FROM dbo.UserCredentials      WHERE UserId = @UserId;
        DELETE FROM dbo.Users                WHERE UserId = @UserId;

        COMMIT;
        SELECT CAST(N'Deleted' AS NVARCHAR(20)) AS Status;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK;
        SELECT CAST(N'Error' AS NVARCHAR(20)) AS Status;
    END CATCH
END
GO
