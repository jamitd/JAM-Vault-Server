CREATE PROCEDURE [dbo].[AdminTwoStep_ReadById]
    @Id UNIQUEIDENTIFIER
AS
BEGIN
    SET NOCOUNT ON

    SELECT
        *
    FROM
        [dbo].[AdminTwoStepView]
    WHERE
        [Id] = @Id
END
