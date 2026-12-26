CREATE PROCEDURE [dbo].[AdminTwoStep_ReadByEmail]
    @Email NVARCHAR(256)
AS
BEGIN
    SET NOCOUNT ON

    SELECT
        *
    FROM
        [dbo].[AdminTwoStepView]
    WHERE
        [Email] = @Email
END
