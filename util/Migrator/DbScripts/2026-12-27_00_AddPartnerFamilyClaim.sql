IF OBJECT_ID('[dbo].[PartnerFamilyClaim]') IS NULL
BEGIN
    CREATE TABLE [dbo].[PartnerFamilyClaim]
    (
        [Id]                 UNIQUEIDENTIFIER NOT NULL,
        [PartnerMemberId]    UNIQUEIDENTIFIER NOT NULL,
        [OrganizationId]     UNIQUEIDENTIFIER NULL,
        [InvitationCode]     UNIQUEIDENTIFIER NULL,
        [InvitationDate]     DATETIME2(7) NULL,
        [InvitationsSent]    INT NOT NULL,
        [PersonalEmailsSent] INT NOT NULL,
        [ClaimedDate]        DATETIME2(7) NULL,
        [Offer]              TINYINT NOT NULL,
        [PaidUntil]          DATETIME2(7) NULL,
        [EndedDate]          DATETIME2(7) NULL,
        [CreationDate]       DATETIME2(7) NOT NULL,
        [RevisionDate]       DATETIME2(7) NOT NULL,
        CONSTRAINT [PK_PartnerFamilyClaim] PRIMARY KEY CLUSTERED ([Id] ASC),
        CONSTRAINT [FK_PartnerFamilyClaim_PartnerMember] FOREIGN KEY ([PartnerMemberId]) REFERENCES [dbo].[PartnerMember] ([Id]) ON DELETE CASCADE
    );

    CREATE UNIQUE NONCLUSTERED INDEX [IX_PartnerFamilyClaim_PartnerMemberId]
        ON [dbo].[PartnerFamilyClaim]([PartnerMemberId] ASC);

    CREATE UNIQUE NONCLUSTERED INDEX [IX_PartnerFamilyClaim_OrganizationId]
        ON [dbo].[PartnerFamilyClaim]([OrganizationId] ASC)
        WHERE [OrganizationId] IS NOT NULL;
END
GO

CREATE OR ALTER VIEW [dbo].[PartnerFamilyClaimView]
AS
SELECT
    *
FROM
    [dbo].[PartnerFamilyClaim]
GO

CREATE OR ALTER PROCEDURE [dbo].[PartnerFamilyClaim_Create]
    @Id                 UNIQUEIDENTIFIER OUTPUT,
    @PartnerMemberId    UNIQUEIDENTIFIER,
    @OrganizationId     UNIQUEIDENTIFIER = NULL,
    @InvitationCode     UNIQUEIDENTIFIER = NULL,
    @InvitationDate     DATETIME2(7) = NULL,
    @InvitationsSent    INT,
    @PersonalEmailsSent INT,
    @ClaimedDate        DATETIME2(7) = NULL,
    @Offer              TINYINT,
    @PaidUntil          DATETIME2(7) = NULL,
    @EndedDate          DATETIME2(7) = NULL,
    @CreationDate       DATETIME2(7),
    @RevisionDate       DATETIME2(7)
AS
BEGIN
    SET NOCOUNT ON

    INSERT INTO [dbo].[PartnerFamilyClaim]
    (
        [Id],
        [PartnerMemberId],
        [OrganizationId],
        [InvitationCode],
        [InvitationDate],
        [InvitationsSent],
        [PersonalEmailsSent],
        [ClaimedDate],
        [Offer],
        [PaidUntil],
        [EndedDate],
        [CreationDate],
        [RevisionDate]
    )
    VALUES
    (
        @Id,
        @PartnerMemberId,
        @OrganizationId,
        @InvitationCode,
        @InvitationDate,
        @InvitationsSent,
        @PersonalEmailsSent,
        @ClaimedDate,
        @Offer,
        @PaidUntil,
        @EndedDate,
        @CreationDate,
        @RevisionDate
    )
END
GO

CREATE OR ALTER PROCEDURE [dbo].[PartnerFamilyClaim_Update]
    @Id                 UNIQUEIDENTIFIER,
    @PartnerMemberId    UNIQUEIDENTIFIER,
    @OrganizationId     UNIQUEIDENTIFIER = NULL,
    @InvitationCode     UNIQUEIDENTIFIER = NULL,
    @InvitationDate     DATETIME2(7) = NULL,
    @InvitationsSent    INT,
    @PersonalEmailsSent INT,
    @ClaimedDate        DATETIME2(7) = NULL,
    @Offer              TINYINT,
    @PaidUntil          DATETIME2(7) = NULL,
    @EndedDate          DATETIME2(7) = NULL,
    @CreationDate       DATETIME2(7),
    @RevisionDate       DATETIME2(7)
AS
BEGIN
    SET NOCOUNT ON

    UPDATE
        [dbo].[PartnerFamilyClaim]
    SET
        [PartnerMemberId] = @PartnerMemberId,
        [OrganizationId] = @OrganizationId,
        [InvitationCode] = @InvitationCode,
        [InvitationDate] = @InvitationDate,
        [InvitationsSent] = @InvitationsSent,
        [PersonalEmailsSent] = @PersonalEmailsSent,
        [ClaimedDate] = @ClaimedDate,
        [Offer] = @Offer,
        [PaidUntil] = @PaidUntil,
        [EndedDate] = @EndedDate,
        [CreationDate] = @CreationDate,
        [RevisionDate] = @RevisionDate
    WHERE
        [Id] = @Id
END
GO

CREATE OR ALTER PROCEDURE [dbo].[PartnerFamilyClaim_DeleteById]
    @Id UNIQUEIDENTIFIER
AS
BEGIN
    SET NOCOUNT ON

    DELETE
    FROM
        [dbo].[PartnerFamilyClaim]
    WHERE
        [Id] = @Id
END
GO

CREATE OR ALTER PROCEDURE [dbo].[PartnerFamilyClaim_ReadById]
    @Id UNIQUEIDENTIFIER
AS
BEGIN
    SET NOCOUNT ON

    SELECT
        *
    FROM
        [dbo].[PartnerFamilyClaimView]
    WHERE
        [Id] = @Id
END
GO

CREATE OR ALTER PROCEDURE [dbo].[PartnerFamilyClaim_ReadByOrganizationId]
    @OrganizationId UNIQUEIDENTIFIER
AS
BEGIN
    SET NOCOUNT ON

    SELECT
        *
    FROM
        [dbo].[PartnerFamilyClaimView]
    WHERE
        [OrganizationId] = @OrganizationId
END
GO

CREATE OR ALTER PROCEDURE [dbo].[PartnerFamilyClaim_ReadManyByPartnerBusinessId]
    @PartnerBusinessId UNIQUEIDENTIFIER
AS
BEGIN
    SET NOCOUNT ON

    SELECT
        C.*
    FROM
        [dbo].[PartnerFamilyClaimView] C
    INNER JOIN
        [dbo].[PartnerMember] M ON M.[Id] = C.[PartnerMemberId]
    WHERE
        M.[PartnerBusinessId] = @PartnerBusinessId
END
GO
