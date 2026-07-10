------------------------------------------------------------------------
-- FinSight — Reports: category x "for whom" matrix
--   usp_Report_CategoryForMatrix returns one row per
--   (CategoryId, ForKind, ForUserId) combination for the transactions
--   owned by a given user, optionally narrowed by a posted-date range.
--   For each bucket it returns the transaction count and the signed
--   amount sum (debits negative, credits positive — same convention as
--   the Categories page Total).
--
--   The Reports page loads this matrix per "Apply" and then, in memory,
--   pivots it into one row per category with a column per "for" user,
--   applying the weighting: a transaction for a specific person counts
--   100% to that person; "Both" counts 100% to every person; "50/50"
--   counts 50% to every person; "None"/"All" stay in the "(not set)"
--   column.
--
-- Idempotent: safe to re-run against the live database.
------------------------------------------------------------------------
SET NOCOUNT ON;
GO

IF OBJECT_ID('dbo.usp_Report_CategoryForMatrix') IS NOT NULL
    DROP PROCEDURE dbo.usp_Report_CategoryForMatrix;
GO
CREATE PROCEDURE dbo.usp_Report_CategoryForMatrix
    @OwnerUserId INT,
    @FromDate    DATE = NULL,
    @ToDate      DATE = NULL
AS
BEGIN
    SET NOCOUNT ON;

    SELECT
        t.CategoryId,
        c.Name AS CategoryName,
        t.ForKind,
        t.ForUserId,
        COUNT(*)      AS TxnCount,
        SUM(t.Amount) AS Amount
    FROM dbo.Transactions t
    JOIN dbo.Accounts a ON a.AccountId = t.AccountId
    LEFT JOIN dbo.Categories c ON c.CategoryId = t.CategoryId
    WHERE a.OwnerUserId = @OwnerUserId
      AND (@FromDate IS NULL OR t.PostedDate >= @FromDate)
      AND (@ToDate   IS NULL OR t.PostedDate <= @ToDate)
    GROUP BY t.CategoryId, c.Name, t.ForKind, t.ForUserId;
END
GO
