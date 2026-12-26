CREATE PROCEDURE [dbo].[PartnerEvent_ReadManyDue]
    @Now   DATETIME2(7),
    @Limit INT
AS
BEGIN
    SET NOCOUNT ON

    SELECT TOP (@Limit)
        *
    FROM
        [dbo].[PartnerEventView]
    WHERE
        [NextAttemptDate] <= @Now
    ORDER BY
        [NextAttemptDate],
        [Id]
END
