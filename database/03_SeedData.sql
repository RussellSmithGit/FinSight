/* =====================================================================
   FinSight — Seed data
   Creates security levels and a default administrator account.
   Default login:  admin / ChangeMe123!
   CHANGE THIS PASSWORD after first sign-in.
   ===================================================================== */

SET NOCOUNT ON;

-- Security levels
IF NOT EXISTS (SELECT 1 FROM dbo.SecurityLevels WHERE Name = 'Administrator')
    INSERT dbo.SecurityLevels (Name, Description, Rank) VALUES ('Administrator', 'Full access to all features.', 100);
IF NOT EXISTS (SELECT 1 FROM dbo.SecurityLevels WHERE Name = 'Standard')
    INSERT dbo.SecurityLevels (Name, Description, Rank) VALUES ('Standard', 'Day-to-day account and report access.', 50);
IF NOT EXISTS (SELECT 1 FROM dbo.SecurityLevels WHERE Name = 'ReadOnly')
    INSERT dbo.SecurityLevels (Name, Description, Rank) VALUES ('ReadOnly', 'View-only access.', 10);

DECLARE @AdminLevelId INT = (SELECT SecurityLevelId FROM dbo.SecurityLevels WHERE Name = 'Administrator');

-- Default pages and permissions for the Administrator level.
DECLARE @pages TABLE (PageKey NVARCHAR(100));
INSERT @pages VALUES ('home'), ('import'), ('transactions'), ('categories'), ('links'), ('reports'), ('admin.security'), ('admin.users'), ('profile');

INSERT dbo.PagePermissions (SecurityLevelId, PageKey, CanView)
SELECT @AdminLevelId, p.PageKey, 1
FROM @pages p
WHERE NOT EXISTS (SELECT 1 FROM dbo.PagePermissions pp
                  WHERE pp.SecurityLevelId = @AdminLevelId AND pp.PageKey = p.PageKey);

-- Default admin user
IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE UserName = 'admin')
BEGIN
    INSERT dbo.Users (UserName, FullName, Email) VALUES ('admin', 'FinSight Administrator', 'admin@finsight.local');
    DECLARE @AdminUserId INT = SCOPE_IDENTITY();

    INSERT dbo.UserCredentials (UserId, PasswordHash) VALUES (@AdminUserId, 0x00);
    EXEC dbo.usp_User_SetPassword @UserId = @AdminUserId, @NewPassword = N'ChangeMe123!';

    INSERT dbo.UserSecurityLevels (UserId, SecurityLevelId) VALUES (@AdminUserId, @AdminLevelId);
END
GO
