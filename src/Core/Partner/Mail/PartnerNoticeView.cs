using Bit.Core.Platform.Mail.Mailer;

namespace Bit.Core.Partner.Mail;

public class PartnerNoticeView : BaseMailView
{
    public required string Title { get; init; }
    public required IReadOnlyList<string> Paragraphs { get; init; }
    public string? ButtonText { get; init; }
    public string? ButtonUrl { get; init; }
}

public class PartnerNoticeMail : BaseMail<PartnerNoticeView>
{
    public override string Subject { get; set; } = string.Empty;
}
