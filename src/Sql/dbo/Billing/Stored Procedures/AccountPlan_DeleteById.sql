CREATE PROCEDURE [dbo].[AccountPlan_DeleteById]
    @Id UNIQUEIDENTIFIER
AS
BEGIN
    SET NOCOUNT ON

    DELETE
    FROM
        [dbo].[AccountPlan]
    WHERE
        [Id] = @Id
END
