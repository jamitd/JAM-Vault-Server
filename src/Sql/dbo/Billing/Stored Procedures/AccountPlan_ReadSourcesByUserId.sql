CREATE PROCEDURE [dbo].[AccountPlan_ReadSourcesByUserId]
    @UserId UNIQUEIDENTIFIER
AS
BEGIN
    SET NOCOUNT ON

    -- The plan the user pays for personally
    SELECT
        CAST(NULL AS UNIQUEIDENTIFIER) AS [OrganizationId],
        AP.[Id] AS [PlanId],
        AP.[Type],
        AP.[ValidUntil],
        AP.[SuspendedDate]
    FROM
        [dbo].[AccountPlanView] AP
    WHERE
        AP.[UserId] = @UserId

    UNION ALL

    -- Every organization the user belongs to, with its plan if it has one
    SELECT
        OU.[OrganizationId],
        AP.[Id] AS [PlanId],
        AP.[Type],
        AP.[ValidUntil],
        AP.[SuspendedDate]
    FROM
        [dbo].[OrganizationUserView] OU
    INNER JOIN
        [dbo].[OrganizationView] O ON O.[Id] = OU.[OrganizationId]
    LEFT JOIN
        [dbo].[AccountPlanView] AP ON AP.[OrganizationId] = OU.[OrganizationId]
    WHERE
        OU.[UserId] = @UserId
        AND OU.[Status] = 2 -- Confirmed
        AND O.[Enabled] = 1
END
