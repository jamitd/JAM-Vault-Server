CREATE PROCEDURE [dbo].[PartnerBusiness_ReadManyWaitingForDomain]
AS
BEGIN
    SET NOCOUNT ON

    SELECT
        B.*
    FROM
        [dbo].[PartnerBusinessView] B
    WHERE
        B.[FirstOwnerEmail] IS NOT NULL
        OR EXISTS (
            SELECT
                1
            FROM
                [dbo].[OrganizationDomain] D
            WHERE
                D.[OrganizationId] = B.[OrganizationId]
                AND D.[VerifiedDate] IS NULL
        )
END
