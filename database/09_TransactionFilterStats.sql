------------------------------------------------------------------------
-- FinSight — Transaction filter statistics
--   usp_Transaction_GetFilterStats returns the MIN/MAX amount and the
--   MIN/MAX posted date for the transactions visible under a given
--   account/owner scope. The Transactions page calls this on load (and
--   when the account selection changes) so the amount-range slider knows
--   its bounds and the From/To date pickers can be constrained to the
--   range of dates that actually exist.
--
-- Idempotent: safe to re-run against the live database.
------------------------------------------------------------------------
SET NOCOUNT ON;
GO

IF OBJECT_ID('dbo.usp_Transaction_GetFilterStats') IS NOT NULL
    DROP PROCEDURE dbo.usp_Transaction_GetFilterStats;
GO
CREATE PROCEDURE dbo.usp_Transaction_GetFilterStats
    @AccountId   INT = NULL,
    @OwnerUserId INT = NULL
AS
BEGIN
    SET NOCOUNT ON;

    SELECT
        MIN(t.Amount)               AS MinAmount,
        MAX(t.Amount)               AS MaxAmount,
        MIN(t.PostedDate)           AS MinDate,
        MAX(t.PostedDate)           AS MaxDate,
        COUNT(*)                    AS TransactionCount
    FROM dbo.Transactions t
    JOIN dbo.Accounts a ON a.AccountId = t.AccountId
    WHERE (@AccountId   IS NULL OR t.AccountId    = @AccountId)
      AND (@OwnerUserId IS NULL OR a.OwnerUserId  = @OwnerUserId);
END
GO
