CREATE PROCEDURE [dbo].[PartnerFamilyClaim_Create]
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
