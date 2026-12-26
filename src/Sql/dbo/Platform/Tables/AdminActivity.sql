CREATE TABLE [dbo].[AdminActivity]
(
    [Id]           UNIQUEIDENTIFIER NOT NULL,
    [AdminEmail]   NVARCHAR(256)    NOT NULL,
    [Type]         TINYINT          NOT NULL,
    [TargetType]   TINYINT          NOT NULL,
    [TargetId]     UNIQUEIDENTIFIER NULL,
    [Detail]       NVARCHAR(200)    NULL,
    [CreationDate] DATETIME2(7)     NOT NULL,
    CONSTRAINT [PK_AdminActivity] PRIMARY KEY CLUSTERED ([Id] ASC)
);
GO

CREATE NONCLUSTERED INDEX [IX_AdminActivity_CreationDate]
    ON [dbo].[AdminActivity]([CreationDate] ASC);
GO

CREATE NONCLUSTERED INDEX [IX_AdminActivity_TargetId]
    ON [dbo].[AdminActivity]([TargetId] ASC);
GO
