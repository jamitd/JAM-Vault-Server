CREATE PROCEDURE [dbo].[PartnerManualApproval_Create]
    @Id                UNIQUEIDENTIFIER,
    @PartnerBusinessId UNIQUEIDENTIFIER,
    @RequestId         NVARCHAR(64),
    @RequestVersion    NVARCHAR(64),
    @Description       NVARCHAR(2000),
    @Reason            NVARCHAR(500),
    @ApprovedBy        NVARCHAR(256),
    @ProcessedDate     DATETIME2(7) = NULL,
    @Problem           NVARCHAR(500) = NULL,
    @CreationDate      DATETIME2(7)
AS
BEGIN
    SET NOCOUNT ON

    INSERT INTO [dbo].[PartnerManualApproval]
    (
        [Id],
        [PartnerBusinessId],
        [RequestId],
        [RequestVersion],
        [Description],
        [Reason],
        [ApprovedBy],
        [ProcessedDate],
        [Problem],
        [CreationDate]
    )
    VALUES
    (
        @Id,
        @PartnerBusinessId,
        @RequestId,
        @RequestVersion,
        @Description,
        @Reason,
        @ApprovedBy,
        @ProcessedDate,
        @Problem,
        @CreationDate
    )
END
