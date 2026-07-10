/* =====================================================================
   FinSight — Payment link procedures
   Links a checking/savings payment transaction to the matching
   credit-card payment transaction.
   ===================================================================== */

IF OBJECT_ID('dbo.usp_PaymentLink_GetUnlinkedByAccount') IS NOT NULL DROP PROCEDURE dbo.usp_PaymentLink_GetUnlinkedByAccount;
GO
CREATE PROCEDURE dbo.usp_PaymentLink_GetUnlinkedByAccount
    @AccountId INT,
    @OwnerUserId INT,
    @Top INT = 500
AS
BEGIN
    SET NOCOUNT ON;

    SELECT TOP (@Top)
           t.TransactionId, t.AccountId, t.PostedDate, t.Description, t.Amount,
           t.CategoryId, c.Name AS CategoryName, t.ImportBatchId, t.CreatedUtc
    FROM dbo.Transactions t
    JOIN dbo.Accounts a ON a.AccountId = t.AccountId
    LEFT JOIN dbo.Categories c ON c.CategoryId = t.CategoryId
    WHERE t.AccountId = @AccountId
      AND a.OwnerUserId = @OwnerUserId
      AND NOT EXISTS (
          SELECT 1 FROM dbo.PaymentLinks pl
          WHERE pl.CheckingTransactionId = t.TransactionId
             OR pl.CreditCardTransactionId = t.TransactionId)
    ORDER BY t.PostedDate DESC, t.TransactionId DESC;
END
GO

IF OBJECT_ID('dbo.usp_PaymentLink_GetByOwner') IS NOT NULL DROP PROCEDURE dbo.usp_PaymentLink_GetByOwner;
GO
CREATE PROCEDURE dbo.usp_PaymentLink_GetByOwner
    @OwnerUserId INT
AS
BEGIN
    SET NOCOUNT ON;

    SELECT pl.PaymentLinkId, pl.CreatedUtc,
           ct.TransactionId  AS CheckingTransactionId,
           ct.PostedDate     AS CheckingDate,
           ct.Description     AS CheckingDescription,
           ct.Amount         AS CheckingAmount,
           ca.Name           AS CheckingAccountName,
           cct.TransactionId AS CreditCardTransactionId,
           cct.PostedDate    AS CreditCardDate,
           cct.Description    AS CreditCardDescription,
           cct.Amount        AS CreditCardAmount,
           cca.Name          AS CreditCardAccountName
    FROM dbo.PaymentLinks pl
    JOIN dbo.Transactions ct  ON ct.TransactionId  = pl.CheckingTransactionId
    JOIN dbo.Accounts     ca  ON ca.AccountId      = ct.AccountId
    JOIN dbo.Transactions cct ON cct.TransactionId = pl.CreditCardTransactionId
    JOIN dbo.Accounts     cca ON cca.AccountId     = cct.AccountId
    WHERE ca.OwnerUserId = @OwnerUserId
    ORDER BY pl.CreatedUtc DESC, pl.PaymentLinkId DESC;
END
GO

IF OBJECT_ID('dbo.usp_PaymentLink_Create') IS NOT NULL DROP PROCEDURE dbo.usp_PaymentLink_Create;
GO
CREATE PROCEDURE dbo.usp_PaymentLink_Create
    @CheckingTransactionId   BIGINT,
    @CreditCardTransactionId BIGINT,
    @OwnerUserId             INT
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @PaymentLinkId INT = 0;
    DECLARE @Status NVARCHAR(40);

    -- Checking side must be an account the user owns of type Checking(1) or Savings(2).
    IF NOT EXISTS (
        SELECT 1 FROM dbo.Transactions t
        JOIN dbo.Accounts a ON a.AccountId = t.AccountId
        WHERE t.TransactionId = @CheckingTransactionId
          AND a.OwnerUserId = @OwnerUserId
          AND a.AccountType IN (1, 2))
        SET @Status = 'InvalidChecking';
    -- Credit card side must be a CreditCard(3) account the user owns.
    ELSE IF NOT EXISTS (
        SELECT 1 FROM dbo.Transactions t
        JOIN dbo.Accounts a ON a.AccountId = t.AccountId
        WHERE t.TransactionId = @CreditCardTransactionId
          AND a.OwnerUserId = @OwnerUserId
          AND a.AccountType = 3)
        SET @Status = 'InvalidCreditCard';
    -- Neither transaction may already be part of a link.
    ELSE IF EXISTS (
        SELECT 1 FROM dbo.PaymentLinks
        WHERE CheckingTransactionId = @CheckingTransactionId
           OR CreditCardTransactionId = @CreditCardTransactionId
           OR CheckingTransactionId = @CreditCardTransactionId
           OR CreditCardTransactionId = @CheckingTransactionId)
        SET @Status = 'AlreadyLinked';
    ELSE
    BEGIN
        INSERT dbo.PaymentLinks (CheckingTransactionId, CreditCardTransactionId, CreatedUtc)
        VALUES (@CheckingTransactionId, @CreditCardTransactionId, SYSUTCDATETIME());
        SET @PaymentLinkId = SCOPE_IDENTITY();
        SET @Status = 'OK';
    END

    SELECT @Status AS Status, @PaymentLinkId AS PaymentLinkId;
END
GO

IF OBJECT_ID('dbo.usp_PaymentLink_Delete') IS NOT NULL DROP PROCEDURE dbo.usp_PaymentLink_Delete;
GO
CREATE PROCEDURE dbo.usp_PaymentLink_Delete
    @PaymentLinkId INT,
    @OwnerUserId   INT
AS
BEGIN
    SET NOCOUNT ON;

    DELETE pl
    FROM dbo.PaymentLinks pl
    JOIN dbo.Transactions ct ON ct.TransactionId = pl.CheckingTransactionId
    JOIN dbo.Accounts     ca ON ca.AccountId     = ct.AccountId
    WHERE pl.PaymentLinkId = @PaymentLinkId
      AND ca.OwnerUserId = @OwnerUserId;
END
GO
