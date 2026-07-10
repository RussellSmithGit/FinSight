/* =====================================================================
   FinSight — User administration & security-level assignment procedures
   - List users
   - Assign / unassign security levels (a user may have multiple)
   - Resolve the set of page keys a user is allowed to view
   ===================================================================== */

IF OBJECT_ID('dbo.usp_User_GetAll') IS NOT NULL DROP PROCEDURE dbo.usp_User_GetAll;
GO
CREATE PROCEDURE dbo.usp_User_GetAll
AS
BEGIN
    SET NOCOUNT ON;
    SELECT UserId, UserName, FullName, Email, IsActive, CreatedUtc
    FROM dbo.Users
    ORDER BY UserName;
END
GO

IF OBJECT_ID('dbo.usp_UserSecurityLevel_GetByUser') IS NOT NULL DROP PROCEDURE dbo.usp_UserSecurityLevel_GetByUser;
GO
CREATE PROCEDURE dbo.usp_UserSecurityLevel_GetByUser
    @UserId INT
AS
BEGIN
    SET NOCOUNT ON;
    SELECT SecurityLevelId
    FROM dbo.UserSecurityLevels
    WHERE UserId = @UserId;
END
GO

IF OBJECT_ID('dbo.usp_UserSecurityLevel_Add') IS NOT NULL DROP PROCEDURE dbo.usp_UserSecurityLevel_Add;
GO
CREATE PROCEDURE dbo.usp_UserSecurityLevel_Add
    @UserId INT,
    @SecurityLevelId INT
AS
BEGIN
    SET NOCOUNT ON;
    IF NOT EXISTS (SELECT 1 FROM dbo.UserSecurityLevels
                   WHERE UserId = @UserId AND SecurityLevelId = @SecurityLevelId)
        INSERT dbo.UserSecurityLevels (UserId, SecurityLevelId)
        VALUES (@UserId, @SecurityLevelId);
END
GO

IF OBJECT_ID('dbo.usp_UserSecurityLevel_Remove') IS NOT NULL DROP PROCEDURE dbo.usp_UserSecurityLevel_Remove;
GO
CREATE PROCEDURE dbo.usp_UserSecurityLevel_Remove
    @UserId INT,
    @SecurityLevelId INT
AS
BEGIN
    SET NOCOUNT ON;
    DELETE FROM dbo.UserSecurityLevels
    WHERE UserId = @UserId AND SecurityLevelId = @SecurityLevelId;
END
GO

IF OBJECT_ID('dbo.usp_PagePermission_GetAllowedPageKeys') IS NOT NULL DROP PROCEDURE dbo.usp_PagePermission_GetAllowedPageKeys;
GO
CREATE PROCEDURE dbo.usp_PagePermission_GetAllowedPageKeys
    @UserId INT
AS
BEGIN
    SET NOCOUNT ON;
    SELECT DISTINCT pp.PageKey
    FROM dbo.UserSecurityLevels usl
    JOIN dbo.PagePermissions pp ON pp.SecurityLevelId = usl.SecurityLevelId
    WHERE usl.UserId = @UserId
      AND pp.CanView = 1;
END
GO

-- Ensure the Administrator level can view the Transactions page (added after initial seed).
DECLARE @AdminLevelId INT = (SELECT SecurityLevelId FROM dbo.SecurityLevels WHERE Name = 'Administrator');
IF @AdminLevelId IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM dbo.PagePermissions WHERE SecurityLevelId = @AdminLevelId AND PageKey = 'transactions')
    INSERT dbo.PagePermissions (SecurityLevelId, PageKey, CanView) VALUES (@AdminLevelId, 'transactions', 1);
GO
