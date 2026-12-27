CREATE TABLE [dbo].[PartnerFamilyClaim]
(
    [Id]                 UNIQUEIDENTIFIER NOT NULL,
    [PartnerMemberId]    UNIQUEIDENTIFIER NOT NULL,
    [OrganizationId]     UNIQUEIDENTIFIER NULL,
    [InvitationCode]     UNIQUEIDENTIFIER NULL,
    [InvitationDate]     DATETIME2(7) NULL,
    [InvitationsSent]    INT NOT NULL,
    [PersonalEmailsSent] INT NOT NULL,
    [ClaimedDate]        DATETIME2(7) NULL,
    [Offer]              TINYINT NOT NULL,
    [PaidUntil]          DATETIME2(7) NULL,
    [EndedDate]          DATETIME2(7) NULL,
    [CreationDate]       DATETIME2(7) NOT NULL,
    [RevisionDate]       DATETIME2(7) NOT NULL,
    CONSTRAINT [PK_PartnerFamilyClaim] PRIMARY KEY CLUSTERED ([Id] ASC),
    CONSTRAINT [FK_PartnerFamilyClaim_PartnerMember] FOREIGN KEY ([PartnerMemberId]) REFERENCES [dbo].[PartnerMember] ([Id]) ON DELETE CASCADE
);
GO

CREATE UNIQUE NONCLUSTERED INDEX [IX_PartnerFamilyClaim_PartnerMemberId]
    ON [dbo].[PartnerFamilyClaim]([PartnerMemberId] ASC);
GO

CREATE UNIQUE NONCLUSTERED INDEX [IX_PartnerFamilyClaim_OrganizationId]
    ON [dbo].[PartnerFamilyClaim]([OrganizationId] ASC)
    WHERE [OrganizationId] IS NOT NULL;
GO
