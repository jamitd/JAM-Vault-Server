CREATE PROCEDURE [dbo].[AdminActivity_ReadMany]
    @TargetId UNIQUEIDENTIFIER = NULL,
    @Skip INT,
    @Take INT
AS
BEGIN
    SET NOCOUNT ON

    SELECT
        *
    FROM
        [dbo].[AdminActivityView]
    WHERE
        @TargetId IS NULL
        OR [TargetId] = @TargetId
    ORDER BY
        [CreationDate] DESC,
        [Id] DESC
    OFFSET @Skip ROWS
    FETCH NEXT @Take ROWS ONLY
    OPTION (RECOMPILE)
END
