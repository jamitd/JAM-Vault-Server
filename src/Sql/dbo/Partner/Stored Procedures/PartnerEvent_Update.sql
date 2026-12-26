CREATE PROCEDURE [dbo].[PartnerEvent_Update]
    @Id                 UNIQUEIDENTIFIER,
    @BusinessExternalId NVARCHAR(64),
    @MemberExternalId   NVARCHAR(64) = NULL,
    @Attempts           INT,
    @NextAttemptDate    DATETIME2(7),
    @CreationDate       DATETIME2(7)
AS
BEGIN
    SET NOCOUNT ON

    UPDATE
        [dbo].[PartnerEvent]
    SET
        [BusinessExternalId] = @BusinessExternalId,
        [MemberExternalId] = @MemberExternalId,
        [Attempts] = @Attempts,
        [NextAttemptDate] = @NextAttemptDate,
        [CreationDate] = @CreationDate
    WHERE
        [Id] = @Id
END
