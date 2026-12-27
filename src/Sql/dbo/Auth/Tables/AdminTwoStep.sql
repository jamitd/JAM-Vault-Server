CREATE TABLE [dbo].[AdminTwoStep]
(
    [Id]               UNIQUEIDENTIFIER NOT NULL,
    [Email]            NVARCHAR(256)    NOT NULL,
    [ProtectedSecret]  NVARCHAR(MAX)    NOT NULL,
    [RecoveryCodeHash] NVARCHAR(64)     NOT NULL,
    [LastUsedStep]     BIGINT           NOT NULL,
    [FailedAttempts]   INT              NOT NULL,
    [LockedUntil]      DATETIME2(7)     NULL,
    [CreationDate]     DATETIME2(7)     NOT NULL,
    [RevisionDate]     DATETIME2(7)     NOT NULL,
    CONSTRAINT [PK_AdminTwoStep] PRIMARY KEY CLUSTERED ([Id] ASC)
);
GO

CREATE UNIQUE NONCLUSTERED INDEX [IX_AdminTwoStep_Email]
    ON [dbo].[AdminTwoStep]([Email] ASC);
GO
