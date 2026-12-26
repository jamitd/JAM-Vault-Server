CREATE PROCEDURE [dbo].[PartnerEvent_Create]
    @Id                 UNIQUEIDENTIFIER OUTPUT,
    @BusinessExternalId NVARCHAR(64),
    @MemberExternalId   NVARCHAR(64) = NULL,
    @Attempts           INT,
    @NextAttemptDate    DATETIME2(7),
    @CreationDate       DATETIME2(7)
AS
BEGIN
    SET NOCOUNT ON

    INSERT INTO [dbo].[PartnerEvent]
    (
        [Id],
        [BusinessExternalId],
        [MemberExternalId],
        [Attempts],
        [NextAttemptDate],
        [CreationDate]
    )
    VALUES
    (
        @Id,
        @BusinessExternalId,
        @MemberExternalId,
        @Attempts,
        @NextAttemptDate,
        @CreationDate
    )
END
