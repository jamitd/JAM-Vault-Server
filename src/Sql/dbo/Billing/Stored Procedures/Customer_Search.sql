CREATE PROCEDURE [dbo].[Customer_Search]
    @Search NVARCHAR(256) = NULL,
    @Type TINYINT = NULL,
    @Filter TINYINT,
    @Now DATETIME2(7),
    @GraceStart DATETIME2(7),
    @EndingBefore DATETIME2(7),
    @Skip INT,
    @Take INT
AS
BEGIN
    SET NOCOUNT ON

    SELECT
        C.*
    FROM
        [dbo].[CustomerView] C
    WHERE
        (
            @Search IS NULL
            OR CHARINDEX(@Search, C.[Name]) > 0
            OR CHARINDEX(@Search, C.[Email]) > 0
            OR EXISTS (
                SELECT 1
                FROM [dbo].[OrganizationUser] OU
                LEFT JOIN [dbo].[User] U ON U.[Id] = OU.[UserId]
                WHERE
                    C.[Kind] = 0
                    AND OU.[OrganizationId] = C.[Id]
                    AND CHARINDEX(@Search, COALESCE(U.[Email], OU.[Email])) > 0
            )
        )
        AND (@Type IS NULL OR C.[Type] = @Type)
        AND (
            @Filter = 0
            OR (@Filter = 1 AND C.[Invited] = 1)
            OR (@Filter = 2 AND C.[SuspendedDate] IS NULL AND C.[Invited] = 0 AND C.[ValidUntil] < @EndingBefore
                AND C.[ValidUntil] > CASE WHEN C.[Type] = 0 THEN @Now ELSE @GraceStart END)
            OR (@Filter = 3 AND (
                C.[SuspendedDate] IS NOT NULL
                OR (C.[Type] = 0 AND C.[ValidUntil] <= @Now)
                OR (C.[Type] <> 0 AND C.[ValidUntil] <= @GraceStart)
            ))
            OR (@Filter = 4 AND C.[Type] IS NULL)
        )
    ORDER BY
        C.[CreationDate] DESC,
        C.[Id] DESC
    OFFSET @Skip ROWS
    FETCH NEXT @Take ROWS ONLY
    OPTION (RECOMPILE)
END
