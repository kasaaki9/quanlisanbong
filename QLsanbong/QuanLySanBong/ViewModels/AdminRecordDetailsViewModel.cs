namespace QuanLySanBong.ViewModels;

public class AdminRecordDetailsViewModel
{
    public string ModuleId { get; set; } = string.Empty;
    public int RecordId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Subtitle { get; set; } = string.Empty;
    public string Icon { get; set; } = "bi-card-text";
    public string? ImageUrl { get; set; }
    public string Status { get; set; } = string.Empty;
    public string StatusTone { get; set; } = "neutral";
    public List<AdminRecordDetailHighlight> Highlights { get; set; } = new();
    public List<AdminRecordDetailSection> Sections { get; set; } = new();
    public List<AdminRecordRelatedItem> RelatedItems { get; set; } = new();
}

public class AdminRecordDetailHighlight
{
    public string Label { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
    public string Icon { get; set; } = "bi-info-circle";
    public string Tone { get; set; } = "green";
}

public class AdminRecordDetailSection
{
    public string Title { get; set; } = string.Empty;
    public string Icon { get; set; } = "bi-list-ul";
    public List<AdminRecordDetailField> Fields { get; set; } = new();
}

public class AdminRecordDetailField
{
    public string Label { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
}

public class AdminRecordRelatedItem
{
    public string ModuleId { get; set; } = string.Empty;
    public int RecordId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Subtitle { get; set; } = string.Empty;
    public string Icon { get; set; } = "bi-link-45deg";
    public string Badge { get; set; } = string.Empty;
}
