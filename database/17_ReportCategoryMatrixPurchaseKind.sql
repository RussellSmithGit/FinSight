------------------------------------------------------------------------
-- FinSight — Reports: add PurchaseKind to the category matrix
--   Redefines usp_Report_CategoryForMatrix (superseding 16_*) to also
--   group by and return PurchaseKind, alongside the per-bucket date range.
--   The Annual Estimate report uses the per-kind breakdown to compute a
--   category's monthly average:
--     * Monthly-flagged  -> SUM(amount) / COUNT(txns)
--     * Annual-flagged   -> SUM(amount) / COUNT(txns) / 12
--     * any other kind   -> SUM(amount) / inclusive months between that
--                           subset's first and last posted date
--
--   Grouping is finer than before, but the Reports page still pivots by
--   CategoryId and sums, so its totals are unaffected.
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
        t.PurchaseKind,
        COUNT(*)            AS TxnCount,
        SUM(t.Amount)       AS Amount,
        MIN(t.PostedDate)   AS MinDate,
        MAX(t.PostedDate)   AS MaxDate
    FROM dbo.Transactions t
    JOIN dbo.Accounts a ON a.AccountId = t.AccountId
    LEFT JOIN dbo.Categories c ON c.CategoryId = t.CategoryId
    WHERE a.OwnerUserId = @OwnerUserId
      AND (@FromDate IS NULL OR t.PostedDate >= @FromDate)
      AND (@ToDate   IS NULL OR t.PostedDate <= @ToDate)
    GROUP BY t.CategoryId, c.Name, t.ForKind, t.ForUserId, t.PurchaseKind;
END
GO
