------------------------------------------------------------------------
-- FinSight — User profile update
--   usp_User_UpdateProfile lets a user change their own display name
--   (FullName). The username and email are left untouched.
--
-- Idempotent: safe to re-run against the live database.
------------------------------------------------------------------------
SET NOCOUNT ON;
GO

IF OBJECT_ID('dbo.usp_User_UpdateProfile') IS NOT NULL
    DROP PROCEDURE dbo.usp_User_UpdateProfile;
GO
CREATE PROCEDURE dbo.usp_User_UpdateProfile
    @UserId   INT,
    @FullName NVARCHAR(200)
AS
BEGIN
    SET NOCOUNT ON;

    IF @FullName IS NULL OR LEN(LTRIM(RTRIM(@FullName))) = 0
    BEGIN
        SELECT CAST(0 AS BIT) AS Success;
        RETURN;
    END

    UPDATE dbo.Users
    SET FullName = LTRIM(RTRIM(@FullName))
    WHERE UserId = @UserId;

    SELECT CAST(CASE WHEN @@ROWCOUNT > 0 THEN 1 ELSE 0 END AS BIT) AS Success;
END
GO
