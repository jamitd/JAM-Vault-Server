CREATE PROCEDURE [dbo].[AccountInvitation_Create]
    @Id               UNIQUEIDENTIFIER OUTPUT,
    @Email            NVARCHAR(256),
    @ValidUntil       DATETIME2(7) = NULL,
    @PercentOff       TINYINT = NULL,
    @DiscountDuration TINYINT,
    @DiscountReason   NVARCHAR(200) = NULL,
    @SentDate         DATETIME2(7),
    @CreationDate     DATETIME2(7)
AS
BEGIN
    SET NOCOUNT ON

    INSERT INTO [dbo].[AccountInvitation]
    (
        [Id],
        [Email],
        [ValidUntil],
        [PercentOff],
        [DiscountDuration],
        [DiscountReason],
        [SentDate],
        [CreationDate]
    )
    VALUES
    (
        @Id,
        @Email,
        @ValidUntil,
        @PercentOff,
        @DiscountDuration,
        @DiscountReason,
        @SentDate,
        @CreationDate
    )
END
