CREATE PROCEDURE [dbo].[PartnerManualApproval_ReadManyByPartnerBusinessId]
    @PartnerBusinessId UNIQUEIDENTIFIER
AS
BEGIN
    SET NOCOUNT ON

    SELECT
        *
    FROM
        [dbo].[PartnerManualApprovalView]
    WHERE
        [PartnerBusinessId] = @PartnerBusinessId
    ORDER BY
        [CreationDate] ASC
END
