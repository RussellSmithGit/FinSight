/* =====================================================================
   FinSight — Database schema
   Run against a database named FinSight (create it first):
       CREATE DATABASE FinSight;
       GO
       USE FinSight;
       GO
   Then run this script, followed by 02_StoredProcedures.sql and
   03_SeedData.sql.
   ===================================================================== */

IF OBJECT_ID('dbo.PaymentLinks')      IS NOT NULL DROP TABLE dbo.PaymentLinks;
IF OBJECT_ID('dbo.Transactions')      IS NOT NULL DROP TABLE dbo.Transactions;
IF OBJECT_ID('dbo.Categories')        IS NOT NULL DROP TABLE dbo.Categories;
IF OBJECT_ID('dbo.Accounts')          IS NOT NULL DROP TABLE dbo.Accounts;
IF OBJECT_ID('dbo.PagePermissions')   IS NOT NULL DROP TABLE dbo.PagePermissions;
IF OBJECT_ID('dbo.UserSecurityLevels')IS NOT NULL DROP TABLE dbo.UserSecurityLevels;
IF OBJECT_ID('dbo.SecurityLevels')    IS NOT NULL DROP TABLE dbo.SecurityLevels;
IF OBJECT_ID('dbo.UserCredentials')   IS NOT NULL DROP TABLE dbo.UserCredentials;
IF OBJECT_ID('dbo.Users')             IS NOT NULL DROP TABLE dbo.Users;
GO

CREATE TABLE dbo.Users
(
    UserId      INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Users PRIMARY KEY,
    UserName    NVARCHAR(100) NOT NULL CONSTRAINT UQ_Users_UserName UNIQUE,
    FullName    NVARCHAR(200) NOT NULL,
    Email       NVARCHAR(256) NOT NULL,
    IsActive    BIT NOT NULL CONSTRAINT DF_Users_IsActive DEFAULT(1),
    CreatedUtc  DATETIME2(0) NOT NULL CONSTRAINT DF_Users_CreatedUtc DEFAULT(SYSUTCDATETIME())
);
GO

CREATE TABLE dbo.UserCredentials
(
    UserId          INT NOT NULL CONSTRAINT PK_UserCredentials PRIMARY KEY
                        CONSTRAINT FK_UserCredentials_Users REFERENCES dbo.Users(UserId),
    PasswordSalt    UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_UserCredentials_Salt DEFAULT(NEWID()),
    PasswordHash    VARBINARY(64) NOT NULL,
    -- Passkey / WebAuthn credential storage (populated in a later phase).
    PasskeyCredentialId  VARBINARY(512) NULL,
    PasskeyPublicKey     VARBINARY(MAX) NULL,
    PasskeySignCount     BIGINT NULL
);
GO

CREATE TABLE dbo.SecurityLevels
(
    SecurityLevelId INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_SecurityLevels PRIMARY KEY,
    Name            NVARCHAR(100) NOT NULL CONSTRAINT UQ_SecurityLevels_Name UNIQUE,
    Description     NVARCHAR(400) NULL,
    Rank            INT NOT NULL CONSTRAINT DF_SecurityLevels_Rank DEFAULT(0)
);
GO

CREATE TABLE dbo.UserSecurityLevels
(
    UserId          INT NOT NULL CONSTRAINT FK_USL_Users REFERENCES dbo.Users(UserId),
    SecurityLevelId INT NOT NULL CONSTRAINT FK_USL_Levels REFERENCES dbo.SecurityLevels(SecurityLevelId),
    CONSTRAINT PK_UserSecurityLevels PRIMARY KEY (UserId, SecurityLevelId)
);
GO

CREATE TABLE dbo.PagePermissions
(
    PagePermissionId INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_PagePermissions PRIMARY KEY,
    SecurityLevelId  INT NOT NULL CONSTRAINT FK_PagePermissions_Levels REFERENCES dbo.SecurityLevels(SecurityLevelId),
    PageKey          NVARCHAR(100) NOT NULL,
    CanView          BIT NOT NULL CONSTRAINT DF_PagePermissions_CanView DEFAULT(0),
    CONSTRAINT UQ_PagePermissions UNIQUE (SecurityLevelId, PageKey)
);
GO

CREATE TABLE dbo.Accounts
(
    AccountId           INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Accounts PRIMARY KEY,
    OwnerUserId         INT NOT NULL CONSTRAINT FK_Accounts_Users REFERENCES dbo.Users(UserId),
    Name                NVARCHAR(150) NOT NULL,
    AccountType         TINYINT NOT NULL,   -- 1=Checking, 2=Savings, 3=CreditCard
    Institution         NVARCHAR(150) NULL,
    AccountNumberMasked NVARCHAR(40) NULL,
    CreatedUtc          DATETIME2(0) NOT NULL CONSTRAINT DF_Accounts_CreatedUtc DEFAULT(SYSUTCDATETIME())
);
GO

CREATE TABLE dbo.Categories
(
    CategoryId  INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Categories PRIMARY KEY,
    OwnerUserId INT NOT NULL CONSTRAINT FK_Categories_Users REFERENCES dbo.Users(UserId),
    Name        NVARCHAR(100) NOT NULL,
    Color       NVARCHAR(20) NULL,
    CONSTRAINT UQ_Categories UNIQUE (OwnerUserId, Name)
);
GO

CREATE TABLE dbo.Transactions
(
    TransactionId BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Transactions PRIMARY KEY,
    AccountId     INT NOT NULL CONSTRAINT FK_Transactions_Accounts REFERENCES dbo.Accounts(AccountId),
    PostedDate    DATE NOT NULL,
    Description   NVARCHAR(400) NOT NULL,
    Amount        DECIMAL(19,4) NOT NULL,
    CategoryId    INT NULL CONSTRAINT FK_Transactions_Categories REFERENCES dbo.Categories(CategoryId),
    -- Recurrence/purchase kind: 1=OneTime, 2=Regular(default), 3=Annual, 4=Monthly
    PurchaseKind  TINYINT NOT NULL CONSTRAINT DF_Transactions_PurchaseKind DEFAULT(2),
    -- Who the transaction is for: 0=None(default), 1=All, 2=Specific user (ForUserId)
    ForKind       TINYINT NOT NULL CONSTRAINT DF_Transactions_ForKind DEFAULT(0),
    ForUserId     INT NULL CONSTRAINT FK_Transactions_ForUser REFERENCES dbo.Users(UserId),
    ImportBatchId NVARCHAR(50) NULL,
    CreatedUtc    DATETIME2(0) NOT NULL CONSTRAINT DF_Transactions_CreatedUtc DEFAULT(SYSUTCDATETIME())
);
GO
CREATE INDEX IX_Transactions_Account_Date ON dbo.Transactions(AccountId, PostedDate);
GO

CREATE TABLE dbo.PaymentLinks
(
    PaymentLinkId          INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_PaymentLinks PRIMARY KEY,
    CheckingTransactionId  BIGINT NOT NULL CONSTRAINT FK_PaymentLinks_Checking REFERENCES dbo.Transactions(TransactionId),
    CreditCardTransactionId BIGINT NOT NULL CONSTRAINT FK_PaymentLinks_Credit REFERENCES dbo.Transactions(TransactionId),
    CreatedUtc             DATETIME2(0) NOT NULL CONSTRAINT DF_PaymentLinks_CreatedUtc DEFAULT(SYSUTCDATETIME()),
    CONSTRAINT UQ_PaymentLinks UNIQUE (CheckingTransactionId, CreditCardTransactionId)
);
GO
