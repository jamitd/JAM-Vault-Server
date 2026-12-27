CREATE TABLE [dbo].[AccountInvitation]
(
    [Id]               UNIQUEIDENTIFIER NOT NULL,
    [Email]            NVARCHAR(256)    NOT NULL,
    [ValidUntil]       DATETIME2(7)     NULL,
    [PercentOff]       TINYINT          NULL,
    [DiscountDuration] TINYINT          NOT NULL,
    [DiscountReason]   NVARCHAR(200)    NULL,
    [SentDate]         DATETIME2(7)     NOT NULL,
    [CreationDate]     DATETIME2(7)     NOT NULL,
    CONSTRAINT [PK_AccountInvitation] PRIMARY KEY CLUSTERED ([Id] ASC)
);
GO

CREATE UNIQUE NONCLUSTERED INDEX [IX_AccountInvitation_Email]
    ON [dbo].[AccountInvitation]([Email] ASC);
GO
