/* =====================================================================
   FinSight — User deletion + "transactions linked to a user"
   - usp_Transaction_GetByForUser: every transaction whose ForUserId points
     at a given user (used by the User Admin page to show what is linked).
   - usp_User_Delete: safely removes a user. A user that owns financial data
     (Accounts or Categories) is never deleted — that would orphan/destroy
     their transactions — so the proc reports 'OwnsData' instead. Otherwise
     it detaches any transactions that were "for" the user, drops their
     security-level rows and credentials, and deletes the user.
   ===================================================================== */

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
           t.ImportBatchId, t.CreatedUtc
    FROM dbo.Transactions t
    JOIN dbo.Accounts a ON a.AccountId = t.AccountId
    LEFT JOIN dbo.Categories c ON c.CategoryId = t.CategoryId
    LEFT JOIN dbo.Users fu ON fu.UserId = t.ForUserId
    WHERE t.ForUserId = @ForUserId
    ORDER BY t.PostedDate DESC, t.TransactionId DESC;
END
GO

IF OBJECT_ID('dbo.usp_User_Delete') IS NOT NULL DROP PROCEDURE dbo.usp_User_Delete;
GO
CREATE PROCEDURE dbo.usp_User_Delete
    @UserId INT
AS
BEGIN
    SET NOCOUNT ON;

    IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE UserId = @UserId)
    BEGIN
        SELECT CAST(N'NotFound' AS NVARCHAR(20)) AS Status;
        RETURN;
    END

    -- Refuse to delete a data owner: deleting them would orphan their accounts,
    -- categories and transactions. The admin must reassign/remove that data first.
    IF EXISTS (SELECT 1 FROM dbo.Accounts   WHERE OwnerUserId = @UserId)
       OR EXISTS (SELECT 1 FROM dbo.Categories WHERE OwnerUserId = @UserId)
    BEGIN
        SELECT CAST(N'OwnsData' AS NVARCHAR(20)) AS Status;
        RETURN;
    END

    BEGIN TRY
        BEGIN TRAN;

        -- Detach any transactions that were "for" this user so the FK doesn't block
        -- the delete; reset them to the unset owner (ForKind = 0 / None).
        UPDATE dbo.Transactions
            SET ForUserId = NULL, ForKind = 0
            WHERE ForUserId = @UserId;

        DELETE FROM dbo.UserSecurityLevels WHERE UserId = @UserId;
        DELETE FROM dbo.UserCredentials    WHERE UserId = @UserId;
        DELETE FROM dbo.Users              WHERE UserId = @UserId;

        COMMIT;
        SELECT CAST(N'Deleted' AS NVARCHAR(20)) AS Status;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK;
        SELECT CAST(N'Error' AS NVARCHAR(20)) AS Status;
    END CATCH
END
GO
