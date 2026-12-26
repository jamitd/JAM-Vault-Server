CREATE PROCEDURE [dbo].[PartnerBusiness_Create]
    @Id                         UNIQUEIDENTIFIER OUTPUT,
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

    INSERT INTO [dbo].[PartnerBusiness]
    (
        [Id],
        [ExternalId],
        [OrganizationId],
        [Revision],
        [RequestHash],
        [Name],
        [Status],
        [Seats],
        [StudentSeats],
        [FamilyOffer],
        [EmailDomains],
        [FirstOwnerStaffId],
        [FirstOwnerEmail],
        [PendingClose],
        [PendingDomains],
        [PendingRequestedDate],
        [PendingExpirationDate],
        [PendingNotified],
        [ClosedDate],
        [NotifiedState],
        [CreationDate],
        [RevisionDate]
    )
    VALUES
    (
        @Id,
        @ExternalId,
        @OrganizationId,
        @Revision,
        @RequestHash,
        @Name,
        @Status,
        @Seats,
        @StudentSeats,
        @FamilyOffer,
        @EmailDomains,
        @FirstOwnerStaffId,
        @FirstOwnerEmail,
        @PendingClose,
        @PendingDomains,
        @PendingRequestedDate,
        @PendingExpirationDate,
        @PendingNotified,
        @ClosedDate,
        @NotifiedState,
        @CreationDate,
        @RevisionDate
    )
END
