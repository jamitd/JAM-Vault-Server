CREATE TABLE [dbo].[AccountLock]
(
    [Id]             UNIQUEIDENTIFIER NOT NULL,
    [UserId]         UNIQUEIDENTIFIER NOT NULL,
    [OrganizationId] UNIQUEIDENTIFIER NOT NULL,
    [DeletionDate]   DATETIME2(7)     NOT NULL,
    [CreationDate]   DATETIME2(7)     NOT NULL,
    CONSTRAINT [PK_AccountLock] PRIMARY KEY CLUSTERED ([Id] ASC),
    CONSTRAINT [FK_AccountLock_User] FOREIGN KEY ([UserId]) REFERENCES [dbo].[User] ([Id]) ON DELETE CASCADE
);
GO

CREATE UNIQUE NONCLUSTERED INDEX [IX_AccountLock_UserId]
    ON [dbo].[AccountLock]([UserId] ASC);
GO
