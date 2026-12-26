CREATE TABLE [dbo].[AccountPlan]
(
    [Id]             UNIQUEIDENTIFIER NOT NULL,
    [OrganizationId] UNIQUEIDENTIFIER NULL,
    [UserId]         UNIQUEIDENTIFIER NULL,
    [Type]           TINYINT          NOT NULL,
    [ValidUntil]     DATETIME2(7)     NULL,
    [SuspendedDate]  DATETIME2(7)     NULL,
    [CreationDate]   DATETIME2(7)     NOT NULL,
    [RevisionDate]   DATETIME2(7)     NOT NULL,
    CONSTRAINT [PK_AccountPlan] PRIMARY KEY CLUSTERED ([Id] ASC),
    CONSTRAINT [FK_AccountPlan_Organization] FOREIGN KEY ([OrganizationId]) REFERENCES [dbo].[Organization] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_AccountPlan_User] FOREIGN KEY ([UserId]) REFERENCES [dbo].[User] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [CK_AccountPlan_OneHolder] CHECK (([OrganizationId] IS NULL AND [UserId] IS NOT NULL) OR ([OrganizationId] IS NOT NULL AND [UserId] IS NULL))
);
GO

CREATE UNIQUE NONCLUSTERED INDEX [IX_AccountPlan_OrganizationId]
    ON [dbo].[AccountPlan]([OrganizationId] ASC)
    WHERE [OrganizationId] IS NOT NULL;
GO

CREATE UNIQUE NONCLUSTERED INDEX [IX_AccountPlan_UserId]
    ON [dbo].[AccountPlan]([UserId] ASC)
    WHERE [UserId] IS NOT NULL;
GO
