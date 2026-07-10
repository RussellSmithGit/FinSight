------------------------------------------------------------------------
-- FinSight — Reports: add per-category date range to the category matrix
--   Redefines usp_Report_CategoryForMatrix (superseding 14_*) to also
--   return MinDate / MaxDate: the first and last posted date within each
--   (CategoryId, ForKind, ForUserId) bucket. The Annual Estimate report
--   pivots these in memory to the category's overall first/last date and
--   uses the inclusive month span between them to compute the monthly and
--   annual averages (sum of amount / months), rather than dividing by the
--   transaction count.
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
    GROUP BY t.CategoryId, c.Name, t.ForKind, t.ForUserId;
END
GO
