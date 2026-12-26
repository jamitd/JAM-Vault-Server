CREATE TABLE [dbo].[PartnerEvent]
(
    [Id]                 UNIQUEIDENTIFIER NOT NULL,
    [BusinessExternalId] NVARCHAR(64) COLLATE Latin1_General_100_BIN2 NOT NULL,
    [MemberExternalId]   NVARCHAR(64) COLLATE Latin1_General_100_BIN2 NULL,
    [Attempts]           INT NOT NULL,
    [NextAttemptDate]    DATETIME2(7) NOT NULL,
    [CreationDate]       DATETIME2(7) NOT NULL,
    CONSTRAINT [PK_PartnerEvent] PRIMARY KEY CLUSTERED ([Id] ASC)
);
GO

CREATE NONCLUSTERED INDEX [IX_PartnerEvent_NextAttemptDate]
    ON [dbo].[PartnerEvent]([NextAttemptDate] ASC);
GO
