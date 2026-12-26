CREATE PROCEDURE [dbo].[PartnerBusiness_Update]
    @Id                         UNIQUEIDENTIFIER,
    @ExternalId                 NVARCHAR(64),
    @OrganizationId             UNIQUEIDENTIFIER,
    @Revision                   BIGINT,
    @RequestHash                NVARCHAR(64),
    @Name                       NVARCHAR(50),
    @Status                     TINYINT,
    @Seats                      INT,
    @StudentSeats               INT,
    @FamilyOffer                TINYINT,
    @EmailDomains               NVARCHAR(MAX),
    @FirstOwnerStaffId          NVARCHAR(64) = NULL,
    @FirstOwnerEmail            NVARCHAR(256) = NULL,
    @PendingClose               BIT,
    @PendingDomains             NVARCHAR(MAX) = NULL,
    @PendingRequestedDate       DATETIME2(7) = NULL,
    @PendingExpirationDate      DATETIME2(7) = NULL,
    @PendingNotified            BIT,
    @ClosedDate                 DATETIME2(7) = NULL,
    @NotifiedState              NVARCHAR(64),
    @CreationDate               DATETIME2(7),
    @RevisionDate               DATETIME2(7)
AS
BEGIN
    SET NOCOUNT ON

    UPDATE
        [dbo].[PartnerBusiness]
    SET
        [ExternalId] = @ExternalId,
        [OrganizationId] = @OrganizationId,
        [Revision] = @Revision,
        [RequestHash] = @RequestHash,
        [Name] = @Name,
        [Status] = @Status,
        [Seats] = @Seats,
        [StudentSeats] = @StudentSeats,
        [FamilyOffer] = @FamilyOffer,
        [EmailDomains] = @EmailDomains,
        [FirstOwnerStaffId] = @FirstOwnerStaffId,
        [FirstOwnerEmail] = @FirstOwnerEmail,
        [PendingClose] = @PendingClose,
        [PendingDomains] = @PendingDomains,
        [PendingRequestedDate] = @PendingRequestedDate,
        [PendingExpirationDate] = @PendingExpirationDate,
        [PendingNotified] = @PendingNotified,
        [ClosedDate] = @ClosedDate,
        [NotifiedState] = @NotifiedState,
        [CreationDate] = @CreationDate,
        [RevisionDate] = @RevisionDate
    WHERE
        [Id] = @Id
END
