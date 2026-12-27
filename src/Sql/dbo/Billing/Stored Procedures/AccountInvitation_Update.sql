CREATE PROCEDURE [dbo].[AccountInvitation_Update]
    @Id               UNIQUEIDENTIFIER,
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

    UPDATE
        [dbo].[AccountInvitation]
    SET
        [Email] = @Email,
        [ValidUntil] = @ValidUntil,
        [PercentOff] = @PercentOff,
        [DiscountDuration] = @DiscountDuration,
        [DiscountReason] = @DiscountReason,
        [SentDate] = @SentDate,
        [CreationDate] = @CreationDate
    WHERE
        [Id] = @Id
END
