CREATE TABLE [dbo].[PartnerDomainConfirmation]
(
    [Id]                UNIQUEIDENTIFIER NOT NULL,
    [PartnerBusinessId] UNIQUEIDENTIFIER NOT NULL,
    [DomainName]        NVARCHAR(255) NOT NULL,
    [ConfirmedBy]       NVARCHAR(256) NOT NULL,
    [CreationDate]      DATETIME2(7) NOT NULL,
    CONSTRAINT [PK_PartnerDomainConfirmation] PRIMARY KEY CLUSTERED ([Id] ASC),
    CONSTRAINT [FK_PartnerDomainConfirmation_PartnerBusiness] FOREIGN KEY ([PartnerBusinessId]) REFERENCES [dbo].[PartnerBusiness] ([Id]) ON DELETE CASCADE
);
GO

CREATE NONCLUSTERED INDEX [IX_PartnerDomainConfirmation_PartnerBusinessId]
    ON [dbo].[PartnerDomainConfirmation]([PartnerBusinessId] ASC);
GO
