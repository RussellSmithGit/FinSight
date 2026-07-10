------------------------------------------------------------------------
-- FinSight — Dashboard summary matrix
--   usp_Dashboard_GetMatrix returns one aggregated debit/credit bucket
--   per (AccountId, CategoryId, ForKind, ForUserId) combination for the
--   transactions owned by a given user, optionally narrowed by a posted-
--   date range, the "for whom" owner (ForKind/ForUserId) and the
--   frequency (PurchaseKind).
--
--   The Dashboard page loads this matrix once per filter "Apply" and
--   then cross-filters in memory: an account row's totals are the sum of
--   its cells whose category is checked, and a category row's totals are
--   the sum of its cells whose account is checked. Debits (money out,
--   stored as negative amounts) are returned as positive magnitudes;
--   credits (money in) are returned as-is.
--
-- Idempotent: safe to re-run against the live database.
------------------------------------------------------------------------
SET NOCOUNT ON;
GO

IF OBJECT_ID('dbo.usp_Dashboard_GetMatrix') IS NOT NULL
    DROP PROCEDURE dbo.usp_Dashboard_GetMatrix;
GO
CREATE PROCEDURE dbo.usp_Dashboard_GetMatrix
    @OwnerUserId  INT,
    @FromDate     DATE    = NULL,
    @ToDate       DATE    = NULL,
    @ForKind      TINYINT = NULL,   -- 0=None,1=All,2=User,3=Both,4=50/50; NULL = any
    @ForUserId    INT     = NULL,   -- only meaningful when @ForKind = 2 (User)
    @PurchaseKind TINYINT = NULL    -- 1..6; NULL = any frequency
AS
BEGIN
    SET NOCOUNT ON;

    SELECT
        t.AccountId,
        t.CategoryId,
        t.ForKind,
        t.ForUserId,
        SUM(CASE WHEN t.Amount < 0 THEN -t.Amount ELSE 0 END) AS Debit,
        SUM(CASE WHEN t.Amount > 0 THEN  t.Amount ELSE 0 END) AS Credit
    FROM dbo.Transactions t
    JOIN dbo.Accounts a ON a.AccountId = t.AccountId
    WHERE a.OwnerUserId = @OwnerUserId
      AND (@FromDate     IS NULL OR t.PostedDate   >= @FromDate)
      AND (@ToDate       IS NULL OR t.PostedDate   <= @ToDate)
      AND (@ForKind      IS NULL OR t.ForKind       = @ForKind)
      AND (@ForUserId    IS NULL OR t.ForUserId     = @ForUserId)
      AND (@PurchaseKind IS NULL OR t.PurchaseKind  = @PurchaseKind)
    GROUP BY t.AccountId, t.CategoryId, t.ForKind, t.ForUserId;
END
GO
