/* =====================================================================
   FinSight — Stored procedures
   All application data access goes through these procedures
   (ADO.NET + ExecuteReaderAsync; no Entity Framework).
   ===================================================================== */

------------------------------------------------------------------------
-- Helper: hash a password with the per-user salt (SHA2_256).
-- Inlined into procedures via HASHBYTES; kept here for reference.
------------------------------------------------------------------------

IF OBJECT_ID('dbo.usp_User_ValidateCredentials') IS NOT NULL DROP PROCEDURE dbo.usp_User_ValidateCredentials;
GO
CREATE PROCEDURE dbo.usp_User_ValidateCredentials
    @UserName NVARCHAR(100),
    @Password NVARCHAR(256)
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @UserId INT;

    SELECT @UserId = u.UserId
    FROM dbo.Users u
    JOIN dbo.UserCredentials c ON c.UserId = u.UserId
    WHERE u.UserName = @UserName
      AND u.IsActive = 1
      AND c.PasswordHash = HASHBYTES('SHA2_256',
            CAST(c.PasswordSalt AS NVARCHAR(36)) + @Password);

    IF @UserId IS NULL
    BEGIN
        -- Return empty result sets => no match.
        SELECT TOP(0) UserId, UserName, FullName, Email, IsActive, CreatedUtc FROM dbo.Users;
        SELECT TOP(0) SecurityLevelId, Name, Description, Rank FROM dbo.SecurityLevels;
        RETURN;
    END

    EXEC dbo.usp_User_GetById @UserId = @UserId;
END
GO

IF OBJECT_ID('dbo.usp_User_GetById') IS NOT NULL DROP PROCEDURE dbo.usp_User_GetById;
GO
CREATE PROCEDURE dbo.usp_User_GetById
    @UserId INT
AS
BEGIN
    SET NOCOUNT ON;

    SELECT u.UserId, u.UserName, u.FullName, u.Email, u.IsActive, u.CreatedUtc
    FROM dbo.Users u
    WHERE u.UserId = @UserId;

    SELECT s.SecurityLevelId, s.Name, s.Description, s.Rank
    FROM dbo.UserSecurityLevels usl
    JOIN dbo.SecurityLevels s ON s.SecurityLevelId = usl.SecurityLevelId
    WHERE usl.UserId = @UserId
    ORDER BY s.Rank DESC, s.Name;
END
GO

IF OBJECT_ID('dbo.usp_User_GetByUserName') IS NOT NULL DROP PROCEDURE dbo.usp_User_GetByUserName;
GO
CREATE PROCEDURE dbo.usp_User_GetByUserName
    @UserName NVARCHAR(100)
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @UserId INT = (SELECT UserId FROM dbo.Users WHERE UserName = @UserName);
    EXEC dbo.usp_User_GetById @UserId = @UserId;
END
GO

IF OBJECT_ID('dbo.usp_User_ChangePassword') IS NOT NULL DROP PROCEDURE dbo.usp_User_ChangePassword;
GO
CREATE PROCEDURE dbo.usp_User_ChangePassword
    @UserId INT,
    @CurrentPassword NVARCHAR(256),
    @NewPassword NVARCHAR(256)
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @Salt UNIQUEIDENTIFIER;
    DECLARE @Hash VARBINARY(64);

    SELECT @Salt = PasswordSalt, @Hash = PasswordHash
    FROM dbo.UserCredentials
    WHERE UserId = @UserId;

    IF @Hash IS NULL
       OR @Hash <> HASHBYTES('SHA2_256', CAST(@Salt AS NVARCHAR(36)) + @CurrentPassword)
    BEGIN
        SELECT CAST(0 AS BIT) AS Success;
        RETURN;
    END

    -- Rotate the salt and store the new hash.
    DECLARE @NewSalt UNIQUEIDENTIFIER = NEWID();
    UPDATE dbo.UserCredentials
    SET PasswordSalt = @NewSalt,
        PasswordHash = HASHBYTES('SHA2_256', CAST(@NewSalt AS NVARCHAR(36)) + @NewPassword)
    WHERE UserId = @UserId;

    SELECT CAST(1 AS BIT) AS Success;
END
GO

IF OBJECT_ID('dbo.usp_User_SetPassword') IS NOT NULL DROP PROCEDURE dbo.usp_User_SetPassword;
GO
-- Admin / seeding helper: force-set a password.
CREATE PROCEDURE dbo.usp_User_SetPassword
    @UserId INT,
    @NewPassword NVARCHAR(256)
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @NewSalt UNIQUEIDENTIFIER = NEWID();
    UPDATE dbo.UserCredentials
    SET PasswordSalt = @NewSalt,
        PasswordHash = HASHBYTES('SHA2_256', CAST(@NewSalt AS NVARCHAR(36)) + @NewPassword)
    WHERE UserId = @UserId;
END
GO

------------------------------------------------------------------------
-- Security levels & page permissions
------------------------------------------------------------------------

IF OBJECT_ID('dbo.usp_SecurityLevel_GetAll') IS NOT NULL DROP PROCEDURE dbo.usp_SecurityLevel_GetAll;
GO
CREATE PROCEDURE dbo.usp_SecurityLevel_GetAll
AS
BEGIN
    SET NOCOUNT ON;
    SELECT SecurityLevelId, Name, Description, Rank
    FROM dbo.SecurityLevels
    ORDER BY Rank DESC, Name;
END
GO

IF OBJECT_ID('dbo.usp_SecurityLevel_Upsert') IS NOT NULL DROP PROCEDURE dbo.usp_SecurityLevel_Upsert;
GO
CREATE PROCEDURE dbo.usp_SecurityLevel_Upsert
    @SecurityLevelId INT = NULL,
    @Name NVARCHAR(100),
    @Description NVARCHAR(400) = NULL,
    @Rank INT = 0
AS
BEGIN
    SET NOCOUNT ON;

    IF @SecurityLevelId IS NULL
    BEGIN
        INSERT dbo.SecurityLevels (Name, Description, Rank)
        VALUES (@Name, @Description, @Rank);
        SET @SecurityLevelId = SCOPE_IDENTITY();
    END
    ELSE
    BEGIN
        UPDATE dbo.SecurityLevels
        SET Name = @Name, Description = @Description, Rank = @Rank
        WHERE SecurityLevelId = @SecurityLevelId;
    END

    SELECT @SecurityLevelId AS SecurityLevelId;
END
GO

IF OBJECT_ID('dbo.usp_PagePermission_GetByLevel') IS NOT NULL DROP PROCEDURE dbo.usp_PagePermission_GetByLevel;
GO
CREATE PROCEDURE dbo.usp_PagePermission_GetByLevel
    @SecurityLevelId INT
AS
BEGIN
    SET NOCOUNT ON;
    SELECT PagePermissionId, SecurityLevelId, PageKey, CanView
    FROM dbo.PagePermissions
    WHERE SecurityLevelId = @SecurityLevelId
    ORDER BY PageKey;
END
GO

IF OBJECT_ID('dbo.usp_PagePermission_Set') IS NOT NULL DROP PROCEDURE dbo.usp_PagePermission_Set;
GO
CREATE PROCEDURE dbo.usp_PagePermission_Set
    @SecurityLevelId INT,
    @PageKey NVARCHAR(100),
    @CanView BIT
AS
BEGIN
    SET NOCOUNT ON;

    UPDATE dbo.PagePermissions
    SET CanView = @CanView
    WHERE SecurityLevelId = @SecurityLevelId AND PageKey = @PageKey;

    IF @@ROWCOUNT = 0
        INSERT dbo.PagePermissions (SecurityLevelId, PageKey, CanView)
        VALUES (@SecurityLevelId, @PageKey, @CanView);
END
GO
