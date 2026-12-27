CREATE PROCEDURE [dbo].[PartnerFamilyClaim_Update]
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
