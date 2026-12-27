CREATE PROCEDURE [dbo].[AccountPlanDiscount_Create]
    @Id            UNIQUEIDENTIFIER OUTPUT,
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

    INSERT INTO [dbo].[AccountPlanDiscount]
    (
        [Id],
        [AccountPlanId],
        [PercentOff],
        [Duration],
        [Source],
        [Reason],
        [CreationDate],
        [RevisionDate]
    )
    VALUES
    (
        @Id,
        @AccountPlanId,
        @PercentOff,
        @Duration,
        @Source,
        @Reason,
        @CreationDate,
        @RevisionDate
    )
END
