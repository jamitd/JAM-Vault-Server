CREATE PROCEDURE [dbo].[PartnerManualApproval_UpdateOutcome]
    @Id            UNIQUEIDENTIFIER,
    @ProcessedDate DATETIME2(7),
    @Problem       NVARCHAR(500) = NULL
AS
BEGIN
    SET NOCOUNT ON

    UPDATE
        [dbo].[PartnerManualApproval]
    SET
        [ProcessedDate] = @ProcessedDate,
        [Problem] = @Problem
    WHERE
        [Id] = @Id
END
