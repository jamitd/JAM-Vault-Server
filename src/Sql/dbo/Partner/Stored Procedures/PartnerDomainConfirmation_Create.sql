CREATE PROCEDURE [dbo].[PartnerDomainConfirmation_Create]
    @Id                UNIQUEIDENTIFIER,
    @PartnerBusinessId UNIQUEIDENTIFIER,
    @DomainName        NVARCHAR(255),
    @ConfirmedBy       NVARCHAR(256),
    @CreationDate      DATETIME2(7)
AS
BEGIN
    SET NOCOUNT ON

    INSERT INTO [dbo].[PartnerDomainConfirmation]
    (
        [Id],
        [PartnerBusinessId],
        [DomainName],
        [ConfirmedBy],
        [CreationDate]
    )
    VALUES
    (
        @Id,
        @PartnerBusinessId,
        @DomainName,
        @ConfirmedBy,
        @CreationDate
    )
END
