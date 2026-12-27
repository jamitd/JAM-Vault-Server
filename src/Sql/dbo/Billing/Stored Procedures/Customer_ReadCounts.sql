CREATE PROCEDURE [dbo].[Customer_ReadCounts]
    @Now DATETIME2(7),
    @GraceStart DATETIME2(7)
AS
BEGIN
    SET NOCOUNT ON

    SELECT
        COUNT(CASE WHEN C.[Invited] = 0 AND C.[Type] = 0 THEN 1 END) AS [Businesses],
        COUNT(CASE WHEN C.[Invited] = 0 AND C.[Type] = 1 THEN 1 END) AS [Individuals],
        COUNT(CASE WHEN C.[Invited] = 0 AND C.[Type] = 2 THEN 1 END) AS [Families],
        COUNT(CASE WHEN C.[Type] IS NULL THEN 1 END) AS [NoPlan],
        COUNT(CASE WHEN C.[Invited] = 1 THEN 1 END) AS [Invited],
        COUNT(CASE WHEN (
            C.[SuspendedDate] IS NOT NULL
            OR (C.[Type] = 0 AND C.[ValidUntil] <= @Now)
            OR (C.[Type] <> 0 AND C.[ValidUntil] <= @GraceStart)
        ) THEN 1 END) AS [ViewOnly]
    FROM
        [dbo].[CustomerView] C
END
