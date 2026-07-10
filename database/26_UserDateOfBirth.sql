/* =====================================================================
   FinSight — User date of birth
   Adds dbo.Users.DateOfBirth and refreshes the procedures that read or
   write it. Idempotent; safe to re-run.
   ===================================================================== */

IF COL_LENGTH('dbo.Users', 'DateOfBirth') IS NULL
    ALTER TABLE dbo.Users ADD DateOfBirth DATE NULL;
GO

-- ---- List users (now includes DateOfBirth) ----
IF OBJECT_ID('dbo.usp_User_GetAll') IS NOT NULL DROP PROCEDURE dbo.usp_User_GetAll;
GO
CREATE PROCEDURE dbo.usp_User_GetAll
AS
BEGIN
    SET NOCOUNT ON;
    SELECT UserId, UserName, FullName, Email, IsActive, CreatedUtc, DateOfBirth
    FROM dbo.Users
    ORDER BY UserName;
END
GO

-- ---- Get a single user (now includes DateOfBirth) ----
IF OBJECT_ID('dbo.usp_User_GetById') IS NOT NULL DROP PROCEDURE dbo.usp_User_GetById;
GO
CREATE PROCEDURE dbo.usp_User_GetById
    @UserId INT
AS
BEGIN
    SET NOCOUNT ON;

    SELECT u.UserId, u.UserName, u.FullName, u.Email, u.IsActive, u.CreatedUtc, u.DateOfBirth
    FROM dbo.Users u
    WHERE u.UserId = @UserId;

    SELECT s.SecurityLevelId, s.Name, s.Description, s.Rank
    FROM dbo.UserSecurityLevels usl
    JOIN dbo.SecurityLevels s ON s.SecurityLevelId = usl.SecurityLevelId
    WHERE usl.UserId = @UserId
    ORDER BY s.Rank DESC, s.Name;
END
GO

-- ---- Create a user (now accepts an optional DateOfBirth) ----
IF OBJECT_ID('dbo.usp_User_Create') IS NOT NULL DROP PROCEDURE dbo.usp_User_Create;
GO
CREATE PROCEDURE dbo.usp_User_Create
    @UserName        NVARCHAR(100),
    @FullName        NVARCHAR(200),
    @Email           NVARCHAR(256),
    @Password        NVARCHAR(256),
    @SecurityLevelId INT  = NULL,
    @DateOfBirth     DATE = NULL
AS
BEGIN
    SET NOCOUNT ON;

    IF EXISTS (SELECT 1 FROM dbo.Users WHERE UserName = @UserName)
    BEGIN
        SELECT CAST(NULL AS INT) AS UserId, CAST(0 AS BIT) AS Created;
        RETURN;
    END

    INSERT dbo.Users (UserName, FullName, Email, DateOfBirth)
    VALUES (@UserName, @FullName, @Email, @DateOfBirth);
    DECLARE @UserId INT = SCOPE_IDENTITY();

    INSERT dbo.UserCredentials (UserId, PasswordHash) VALUES (@UserId, 0x00);
    EXEC dbo.usp_User_SetPassword @UserId = @UserId, @NewPassword = @Password;

    IF @SecurityLevelId IS NOT NULL
       AND EXISTS (SELECT 1 FROM dbo.SecurityLevels WHERE SecurityLevelId = @SecurityLevelId)
        INSERT dbo.UserSecurityLevels (UserId, SecurityLevelId) VALUES (@UserId, @SecurityLevelId);

    SELECT @UserId AS UserId, CAST(1 AS BIT) AS Created;
END
GO

-- ---- Set / clear a user's date of birth ----
IF OBJECT_ID('dbo.usp_User_SetDateOfBirth') IS NOT NULL DROP PROCEDURE dbo.usp_User_SetDateOfBirth;
GO
CREATE PROCEDURE dbo.usp_User_SetDateOfBirth
    @UserId      INT,
    @DateOfBirth DATE = NULL
AS
BEGIN
    SET NOCOUNT ON;

    UPDATE dbo.Users SET DateOfBirth = @DateOfBirth WHERE UserId = @UserId;
    SELECT CAST(CASE WHEN @@ROWCOUNT > 0 THEN 1 ELSE 0 END AS BIT) AS Success;
END
GO
