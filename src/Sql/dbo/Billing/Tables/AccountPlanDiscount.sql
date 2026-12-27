CREATE TABLE [dbo].[AccountPlanDiscount]
(
    [Id]            UNIQUEIDENTIFIER NOT NULL,
    [AccountPlanId] UNIQUEIDENTIFIER NOT NULL,
    [PercentOff]    TINYINT          NOT NULL,
    [Duration]      TINYINT          NOT NULL,
    [Source]        TINYINT          NOT NULL,
    [Reason]        NVARCHAR(200)    NOT NULL,
    [CreationDate]  DATETIME2(7)     NOT NULL,
    [RevisionDate]  DATETIME2(7)     NOT NULL,
    CONSTRAINT [PK_AccountPlanDiscount] PRIMARY KEY CLUSTERED ([Id] ASC),
    CONSTRAINT [FK_AccountPlanDiscount_AccountPlan] FOREIGN KEY ([AccountPlanId]) REFERENCES [dbo].[AccountPlan] ([Id]) ON DELETE CASCADE
);
GO

CREATE UNIQUE NONCLUSTERED INDEX [IX_AccountPlanDiscount_AccountPlanId]
    ON [dbo].[AccountPlanDiscount]([AccountPlanId] ASC);
GO
