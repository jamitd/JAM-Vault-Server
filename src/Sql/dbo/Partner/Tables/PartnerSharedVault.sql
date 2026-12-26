CREATE TABLE [dbo].[PartnerSharedVault]
(
    [Id]              UNIQUEIDENTIFIER NOT NULL,
    [CollectionId]    UNIQUEIDENTIFIER NOT NULL,
    [Name]            NVARCHAR(200) NOT NULL,
    [CanEdit]         BIT NOT NULL,
    [StudentsAllowed] BIT NOT NULL,
    [CreationDate]    DATETIME2(7) NOT NULL,
    [RevisionDate]    DATETIME2(7) NOT NULL,
    CONSTRAINT [PK_PartnerSharedVault] PRIMARY KEY CLUSTERED ([Id] ASC),
    CONSTRAINT [FK_PartnerSharedVault_Collection] FOREIGN KEY ([CollectionId]) REFERENCES [dbo].[Collection] ([Id]) ON DELETE CASCADE
);
GO

CREATE UNIQUE NONCLUSTERED INDEX [IX_PartnerSharedVault_CollectionId]
    ON [dbo].[PartnerSharedVault]([CollectionId] ASC);
GO
