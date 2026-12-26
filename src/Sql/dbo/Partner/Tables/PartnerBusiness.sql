CREATE TABLE [dbo].[PartnerBusiness]
(
    [Id]                         UNIQUEIDENTIFIER NOT NULL,
    [ExternalId]                 NVARCHAR(64) COLLATE Latin1_General_100_BIN2 NOT NULL,
    [OrganizationId]             UNIQUEIDENTIFIER NOT NULL,
    [Revision]                   BIGINT NOT NULL,
    [RequestHash]                NVARCHAR(64) NOT NULL,
    [Name]                       NVARCHAR(50) NOT NULL,
    [Status]                     TINYINT NOT NULL,
    [Seats]                      INT NOT NULL,
    [StudentSeats]               INT NOT NULL,
    [FamilyOffer]                TINYINT NOT NULL,
    [EmailDomains]               NVARCHAR(MAX) NOT NULL,
    [FirstOwnerStaffId]          NVARCHAR(64) NULL,
    [FirstOwnerEmail]            NVARCHAR(256) NULL,
    [PendingClose]               BIT NOT NULL,
    [PendingDomains]             NVARCHAR(MAX) NULL,
    [PendingRequestedDate]       DATETIME2(7) NULL,
    [PendingExpirationDate]      DATETIME2(7) NULL,
    [PendingNotified]            BIT NOT NULL,
    [ClosedDate]                 DATETIME2(7) NULL,
    [NotifiedState]              NVARCHAR(64) NOT NULL,
    [CreationDate]               DATETIME2(7) NOT NULL,
    [RevisionDate]               DATETIME2(7) NOT NULL,
    CONSTRAINT [PK_PartnerBusiness] PRIMARY KEY CLUSTERED ([Id] ASC)
);
GO

CREATE UNIQUE NONCLUSTERED INDEX [IX_PartnerBusiness_ExternalId]
    ON [dbo].[PartnerBusiness]([ExternalId] ASC);
GO

CREATE UNIQUE NONCLUSTERED INDEX [IX_PartnerBusiness_OrganizationId]
    ON [dbo].[PartnerBusiness]([OrganizationId] ASC);
GO
