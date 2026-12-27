IF OBJECT_ID('[dbo].[PartnerManualApproval]') IS NULL
BEGIN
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

    CREATE NONCLUSTERED INDEX [IX_PartnerManualApproval_PartnerBusinessId]
        ON [dbo].[PartnerManualApproval]([PartnerBusinessId] ASC);
END
GO

CREATE OR ALTER VIEW [dbo].[PartnerManualApprovalView]
AS
SELECT
    *
FROM
    [dbo].[PartnerManualApproval]
GO

CREATE OR ALTER PROCEDURE [dbo].[PartnerManualApproval_Create]
    @Id                UNIQUEIDENTIFIER,
    @PartnerBusinessId UNIQUEIDENTIFIER,
    @RequestId         NVARCHAR(64),
    @RequestVersion    NVARCHAR(64),
    @Description       NVARCHAR(2000),
    @Reason            NVARCHAR(500),
    @ApprovedBy        NVARCHAR(256),
    @ProcessedDate     DATETIME2(7) = NULL,
    @Problem           NVARCHAR(500) = NULL,
    @CreationDate      DATETIME2(7)
AS
BEGIN
    SET NOCOUNT ON

    INSERT INTO [dbo].[PartnerManualApproval]
    (
        [Id],
        [PartnerBusinessId],
        [RequestId],
        [RequestVersion],
        [Description],
        [Reason],
        [ApprovedBy],
        [ProcessedDate],
        [Problem],
        [CreationDate]
    )
    VALUES
    (
        @Id,
        @PartnerBusinessId,
        @RequestId,
        @RequestVersion,
        @Description,
        @Reason,
        @ApprovedBy,
        @ProcessedDate,
        @Problem,
        @CreationDate
    )
END
GO

CREATE OR ALTER PROCEDURE [dbo].[PartnerManualApproval_UpdateOutcome]
    @Id            UNIQUEIDENTIFIER,
    @ProcessedDate DATETIME2(7),
    @Problem       NVARCHAR(500) = NULL
AS
BEGIN
    SET NOCOUNT ON

    UPDATE
        [dbo].[PartnerManualApproval]
    SET
        [ProcessedDate] = @ProcessedDate,
        [Problem] = @Problem
    WHERE
        [Id] = @Id
END
GO

CREATE OR ALTER PROCEDURE [dbo].[PartnerManualApproval_ReadManyByPartnerBusinessId]
    @PartnerBusinessId UNIQUEIDENTIFIER
AS
BEGIN
    SET NOCOUNT ON

    SELECT
        *
    FROM
        [dbo].[PartnerManualApprovalView]
    WHERE
        [PartnerBusinessId] = @PartnerBusinessId
    ORDER BY
        [CreationDate] ASC
END
GO
