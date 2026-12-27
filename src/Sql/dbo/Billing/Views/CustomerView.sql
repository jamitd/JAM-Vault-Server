CREATE VIEW [dbo].[CustomerView]
AS
-- Every organization. An organization is invited until its first owner has set it up.
SELECT
    CAST(0 AS TINYINT) AS [Kind],
    O.[Id],
    O.[Name],
    O.[BillingEmail] AS [Email],
    AP.[Type],
    AP.[ValidUntil],
    AP.[SuspendedDate],
    O.[Seats],
    CAST(CASE WHEN O.[Status] = 0 THEN 1 ELSE 0 END AS BIT) AS [Invited],
    O.[CreationDate]
FROM
    [dbo].[Organization] O
LEFT JOIN
    [dbo].[AccountPlan] AP ON AP.[OrganizationId] = O.[Id]

UNION ALL

-- People with a plan of their own, and people who belong to no organization
SELECT
    CAST(1 AS TINYINT) AS [Kind],
    U.[Id],
    U.[Name],
    U.[Email],
    AP.[Type],
    AP.[ValidUntil],
    AP.[SuspendedDate],
    CAST(NULL AS INT) AS [Seats],
    CAST(0 AS BIT) AS [Invited],
    U.[CreationDate]
FROM
    [dbo].[User] U
LEFT JOIN
    [dbo].[AccountPlan] AP ON AP.[UserId] = U.[Id]
WHERE
    AP.[Id] IS NOT NULL
    OR NOT EXISTS (SELECT 1 FROM [dbo].[OrganizationUser] OU WHERE OU.[UserId] = U.[Id])

UNION ALL

-- Individuals who have not signed up yet
SELECT
    CAST(2 AS TINYINT) AS [Kind],
    AI.[Id],
    CAST(NULL AS NVARCHAR(50)) AS [Name],
    AI.[Email],
    CAST(1 AS TINYINT) AS [Type],
    AI.[ValidUntil],
    CAST(NULL AS DATETIME2(7)) AS [SuspendedDate],
    CAST(NULL AS INT) AS [Seats],
    CAST(1 AS BIT) AS [Invited],
    AI.[CreationDate]
FROM
    [dbo].[AccountInvitation] AI
