CREATE TABLE [dbo].[PartnerManualApproval]
(
    [Id]                UNIQUEIDENTIFIER NOT NULL,
    [PartnerBusinessId] UNIQUEIDENTIFIER NOT NULL,
    [RequestId]         NVARCHAR(64) NOT NULL,
    [RequestVersion]    NVARCHAR(64) NOT NULL,
    [Description]       NVARCHAR(2000) NOT NULL,
    [Reason]            NVARCHAR(500) NOT NULL,
    [ApprovedBy]        NVARCHAR(256) NOT NULL,
    [ProcessedDate]     DATETIME2(7) NULL,
    [Problem]           NVARCHAR(500) NULL,
    [CreationDate]      DATETIME2(7) NOT NULL,
    CONSTRAINT [PK_PartnerManualApproval] PRIMARY KEY CLUSTERED ([Id] ASC),
    CONSTRAINT [FK_PartnerManualApproval_PartnerBusiness] FOREIGN KEY ([PartnerBusinessId]) REFERENCES [dbo].[PartnerBusiness] ([Id]) ON DELETE CASCADE
);
GO

CREATE NONCLUSTERED INDEX [IX_PartnerManualApproval_PartnerBusinessId]
    ON [dbo].[PartnerManualApproval]([PartnerBusinessId] ASC);
GO
