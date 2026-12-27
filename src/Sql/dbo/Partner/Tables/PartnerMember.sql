CREATE TABLE [dbo].[PartnerMember]
(
    [Id]                    UNIQUEIDENTIFIER NOT NULL,
    [PartnerBusinessId]     UNIQUEIDENTIFIER NOT NULL,
    [ExternalId]            NVARCHAR(64) COLLATE Latin1_General_100_BIN2 NOT NULL,
    [Revision]              BIGINT NOT NULL,
    [RequestHash]           NVARCHAR(64) NOT NULL,
    [Type]                  TINYINT NOT NULL,
    [Name]                  NVARCHAR(200) NOT NULL,
    [Email]                 NVARCHAR(256) NOT NULL,
    [WorkVault]             BIT NOT NULL,
    [Role]                  TINYINT NOT NULL,
    [RoleApproved]          BIT NOT NULL,
    [Status]                TINYINT NOT NULL,
    [LeavesAt]              DATETIME2(7) NULL,
    [SharedVaults]          NVARCHAR(MAX) NOT NULL,
    [OrganizationUserId]    UNIQUEIDENTIFIER NULL,
    [NewEmail]              NVARCHAR(256) NULL,
    [NewEmailRequestedDate] DATETIME2(7) NULL,
    [NewEmailConfirmedDate] DATETIME2(7) NULL,
    [LockedDate]            DATETIME2(7) NULL,
    [RemovalDate]           DATETIME2(7) NULL,
    [PendingChange]         TINYINT NULL,
    [PendingReason]         TINYINT NULL,
    [PendingRole]           TINYINT NULL,
    [PendingEmail]          NVARCHAR(256) NULL,
    [PendingLeavesAt]       DATETIME2(7) NULL,
    [PendingRequestedDate]  DATETIME2(7) NULL,
    [PendingExpirationDate] DATETIME2(7) NULL,
    [PendingNotified]       BIT NOT NULL,
    [NotifiedState]         NVARCHAR(64) NOT NULL,
    [CreationDate]          DATETIME2(7) NOT NULL,
    [RevisionDate]          DATETIME2(7) NOT NULL,
    [LeavingEmailsOff]      BIT NOT NULL CONSTRAINT [DF_PartnerMember_LeavingEmailsOff] DEFAULT (0),
    [LeavingEmailDays]      INT NULL,
    [LeavingEmailLeavesAt]  DATETIME2(7) NULL,
    CONSTRAINT [PK_PartnerMember] PRIMARY KEY CLUSTERED ([Id] ASC),
    CONSTRAINT [FK_PartnerMember_PartnerBusiness] FOREIGN KEY ([PartnerBusinessId]) REFERENCES [dbo].[PartnerBusiness] ([Id]) ON DELETE CASCADE
);
GO

CREATE UNIQUE NONCLUSTERED INDEX [IX_PartnerMember_PartnerBusinessId_ExternalId]
    ON [dbo].[PartnerMember]([PartnerBusinessId] ASC, [ExternalId] ASC);
GO
