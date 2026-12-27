CREATE PROCEDURE [dbo].[AdminTwoStep_DeleteById]
    @Id UNIQUEIDENTIFIER
AS
BEGIN
    SET NOCOUNT ON

    DELETE
    FROM
        [dbo].[AdminTwoStep]
    WHERE
        [Id] = @Id
END
