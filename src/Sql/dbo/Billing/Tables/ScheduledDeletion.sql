CREATE TABLE [dbo].[ScheduledDeletion]
(
    [Id]             UNIQUEIDENTIFIER NOT NULL,
    [OrganizationId] UNIQUEIDENTIFIER NULL,
    [UserId]         UNIQUEIDENTIFIER NULL,
    [DeletionDate]   DATETIME2(7)     NOT NULL,
    [WarnedDays]     INT              NULL,
    [WarnedDate]     DATETIME2(7)     NULL,
    [CreationDate]   DATETIME2(7)     NOT NULL,
    [RevisionDate]   DATETIME2(7)     NOT NULL,
    CONSTRAINT [PK_ScheduledDeletion] PRIMARY KEY CLUSTERED ([Id] ASC),
    CONSTRAINT [FK_ScheduledDeletion_Organization] FOREIGN KEY ([OrganizationId]) REFERENCES [dbo].[Organization] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_ScheduledDeletion_User] FOREIGN KEY ([UserId]) REFERENCES [dbo].[User] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [CK_ScheduledDeletion_OneHolder] CHECK (([OrganizationId] IS NULL AND [UserId] IS NOT NULL) OR ([OrganizationId] IS NOT NULL AND [UserId] IS NULL))
);
GO

CREATE UNIQUE NONCLUSTERED INDEX [IX_ScheduledDeletion_OrganizationId]
    ON [dbo].[ScheduledDeletion]([OrganizationId] ASC)
    WHERE [OrganizationId] IS NOT NULL;
GO

CREATE UNIQUE NONCLUSTERED INDEX [IX_ScheduledDeletion_UserId]
    ON [dbo].[ScheduledDeletion]([UserId] ASC)
    WHERE [UserId] IS NOT NULL;
GO
