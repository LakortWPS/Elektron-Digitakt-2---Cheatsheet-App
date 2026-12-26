using System.Text.Json.Serialization;
namespace DigitaktIICompanion;

public sealed class CompanionDatabase
{
    [JsonPropertyName("database_id")] public string DatabaseId { get; set; } = "";
    [JsonPropertyName("database_version")] public string DatabaseVersion { get; set; } = "";
    [JsonPropertyName("coverage")] public Coverage Coverage { get; set; } = new();
    [JsonPropertyName("items")] public List<CompanionItem> Items { get; set; } = new();
    [JsonPropertyName("task_goals")] public List<TaskGoal> TaskGoals { get; set; } = new();
    [JsonPropertyName("glossary")] public List<GlossaryEntry> Glossary { get; set; } = new();
}
public sealed class Coverage
{
    [JsonPropertyName("cheatsheet_items_extracted")] public int ItemsExtracted { get; set; }
    [JsonPropertyName("by_status")] public Dictionary<string,int> ByStatus { get; set; } = new();
}
public sealed class CompanionItem
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("title")] public string Title { get; set; } = "";
    [JsonPropertyName("category")] public string Category { get; set; } = "";
    [JsonPropertyName("item_type")] public string ItemType { get; set; } = "";
    [JsonPropertyName("claim")] public string Claim { get; set; } = "";
    [JsonPropertyName("action")] public string Action { get; set; } = "";
    [JsonPropertyName("steps")] public List<string> Steps { get; set; } = new();
    [JsonPropertyName("controls")] public List<string> Controls { get; set; } = new();
    [JsonPropertyName("expected_outcome")] public string ExpectedOutcome { get; set; } = "";
    [JsonPropertyName("why_it_works")] public string WhyItWorks { get; set; } = "";
    [JsonPropertyName("guidance_scope")] public string GuidanceScope { get; set; } = "";
    [JsonPropertyName("aliases")] public List<string> Aliases { get; set; } = new();
    [JsonPropertyName("english_terms")] public List<string> EnglishTerms { get; set; } = new();
    [JsonPropertyName("task_goals")] public List<string> TaskGoals { get; set; } = new();
    [JsonPropertyName("cheatsheet_version")] public string CheatsheetVersion { get; set; } = "";
    [JsonPropertyName("cheatsheet_page")] public int CheatsheetPage { get; set; }
    [JsonPropertyName("manual_cross_reference")] public ManualReference Manual { get; set; } = new();
    public string TypeLabel => ItemType switch { "copy_workflow" => "Workflow", "shortcut" => "Shortcut", "tip" => "Tipp", "legend" => "Glossar", _ => ItemType };
    public string StatusLabel => Manual.Status switch { "verified" => "VERIFIZIERT", "partial" => "TEILWEISE", "not-found" => "NICHT GEFUNDEN", _ => Manual.Status };
    public string Summary => string.IsNullOrWhiteSpace(Claim) ? Action : Claim;
    public IEnumerable<string> KeyRepresentations => new[] { Claim, Action }.Concat(Steps).Concat(Aliases).Concat(EnglishTerms).Concat(Controls).Where(v => !string.IsNullOrWhiteSpace(v));
}
public sealed class ManualReference
{
    [JsonPropertyName("manual_version")] public string ManualVersion { get; set; } = "";
    [JsonPropertyName("status")] public string Status { get; set; } = "";
    [JsonPropertyName("printed_pages")] public List<int> PrintedPages { get; set; } = new();
    [JsonPropertyName("section")] public string Section { get; set; } = "";
    [JsonPropertyName("uncertainty")] public string Uncertainty { get; set; } = "";
    public string PagesText => PrintedPages.Count == 0 ? "Keine gedruckte Seitenangabe" : string.Join(", ", PrintedPages);
}
public sealed class TaskGoal
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("title")] public string Title { get; set; } = "";
    [JsonPropertyName("aliases")] public List<string> Aliases { get; set; } = new();
    [JsonPropertyName("item_ids")] public List<string> ItemIds { get; set; } = new();
    public override string ToString() => Title;
}
public sealed class GlossaryEntry
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("term")] public string Term { get; set; } = "";
    [JsonPropertyName("definition")] public string Definition { get; set; } = "";
    [JsonPropertyName("related_item_ids")] public List<string> RelatedItemIds { get; set; } = new();
    [JsonPropertyName("source")] public string Source { get; set; } = "";
    public override string ToString() => Term;
}
public sealed class FavoriteCollection
{
    public string Name { get; set; } = "";
    public List<string> ItemIds { get; set; } = new();
}
public sealed class LocalUserData
{
    public HashSet<string> Favorites { get; set; } = new(StringComparer.Ordinal);
    public List<FavoriteCollection> Collections { get; set; } = new();
    public List<string> History { get; set; } = new();
    public string? ActiveCollection { get; set; }
}
