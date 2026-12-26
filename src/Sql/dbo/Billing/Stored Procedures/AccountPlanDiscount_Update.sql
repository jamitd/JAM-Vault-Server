CREATE PROCEDURE [dbo].[AccountPlanDiscount_Update]
    @Id            UNIQUEIDENTIFIER,
    @AccountPlanId UNIQUEIDENTIFIER,
    @PercentOff    TINYINT,
    @Duration      TINYINT,
    @Source        TINYINT,
    @Reason        NVARCHAR(200),
    @CreationDate  DATETIME2(7),
    @RevisionDate  DATETIME2(7)
AS
BEGIN
    SET NOCOUNT ON

    UPDATE
        [dbo].[AccountPlanDiscount]
    SET
        [AccountPlanId] = @AccountPlanId,
        [PercentOff] = @PercentOff,
        [Duration] = @Duration,
        [Source] = @Source,
        [Reason] = @Reason,
        [CreationDate] = @CreationDate,
        [RevisionDate] = @RevisionDate
    WHERE
        [Id] = @Id
END
