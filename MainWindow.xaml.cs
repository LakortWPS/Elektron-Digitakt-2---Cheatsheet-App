using System.IO;
using System.Text.Json;
using System.Diagnostics;
using Microsoft.Win32;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using DigitaktIICompanion;
using Json.Schema;

namespace DigitaktIICompanion;

public partial class MainWindow : Window
{
    private List<CompanionItem> _items = new();
    private List<TaskGoal> _goals = new();
    private List<GlossaryEntry> _glossary = new();
    private LocalUserData _user = new();
    private readonly string _userPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DigitaktIICompanion", "user-data.json");
    private bool _updating;
    private CompanionItem? _displayedItem;

    public MainWindow()
    {
        InitializeComponent();
        LoadUserData();
        try
        {
            var dataDirectory = Path.Combine(AppContext.BaseDirectory, "Data");
            var schemaPath = Path.Combine(dataDirectory, "digitakt_ii_companion_schema.json");
            var dataPath = Path.Combine(dataDirectory, "digitakt_ii_companion_database.json");
            if (!File.Exists(schemaPath) || !File.Exists(dataPath)) throw new InvalidDataException("Die lokale JSON-Datenbank oder ihr Schema fehlt.");
            var schema = JsonSchema.FromText(File.ReadAllText(schemaPath));
            using var document = JsonDocument.Parse(File.ReadAllText(dataPath));
            var evaluation = schema.Evaluate(document.RootElement, new EvaluationOptions { OutputFormat = OutputFormat.List });
            if (!evaluation.IsValid) throw new InvalidDataException($"Datenbank verletzt das Draft 2020-12-Schema: {evaluation}");
            var db = document.RootElement.Deserialize<CompanionDatabase>() ?? throw new InvalidDataException("JSON-Wurzel konnte nicht geladen werden.");
            if (db.Items.Count != db.Coverage.ItemsExtracted || db.Items.Select(i => i.Id).Distinct(StringComparer.Ordinal).Count() != db.Items.Count)
                throw new InvalidDataException("Datenbankeintragszahl oder IDs sind inkonsistent.");
            var itemIds = db.Items.Select(i => i.Id).ToHashSet(StringComparer.Ordinal);
            var goalIds = db.TaskGoals.Select(g => g.Id).ToHashSet(StringComparer.Ordinal);
            var itemById = db.Items.ToDictionary(i => i.Id, StringComparer.Ordinal);
            var goalById = db.TaskGoals.ToDictionary(g => g.Id, StringComparer.Ordinal);
            if (goalIds.Count != db.TaskGoals.Count || db.Glossary.Select(g => g.Id).Distinct(StringComparer.Ordinal).Count() != db.Glossary.Count)
                throw new InvalidDataException("Ziel- oder Glossar-IDs sind nicht eindeutig.");
            foreach (var goal in db.TaskGoals)
                foreach (var id in goal.ItemIds)
                    if (!itemIds.Contains(id) || !itemById[id].TaskGoals.Contains(goal.Id, StringComparer.Ordinal))
                        throw new InvalidDataException($"Ungültiger oder nicht reziproker Aufgabenlink: {goal.Id} → {id}.");
            foreach (var item in db.Items)
                foreach (var id in item.TaskGoals)
                    if (!goalIds.Contains(id) || !goalById[id].ItemIds.Contains(item.Id, StringComparer.Ordinal))
                        throw new InvalidDataException($"Ungültiger oder nicht reziproker Itemlink: {item.Id} → {id}.");
            foreach (var entry in db.Glossary)
                if (entry.RelatedItemIds.Any(id => !itemIds.Contains(id)))
                    throw new InvalidDataException($"Glossareintrag {entry.Id} verweist auf eine unbekannte Karte.");
            _items = db.Items; _goals = db.TaskGoals; _glossary = db.Glossary;
            PopulateFilters(); RefreshUserControls(); RefreshList();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Start abgebrochen: Die Offline-Datenbank oder ihr JSON-Schema ist ungültig.\n\n{ex.Message}", "Datenbank-/Schemafehler", MessageBoxButton.OK, MessageBoxImage.Error);
            Application.Current.Shutdown();
        }
    }
    private void LoadUserData()
    {
        try { if (File.Exists(_userPath)) _user = JsonSerializer.Deserialize<LocalUserData>(File.ReadAllText(_userPath)) ?? new(); }
        catch { _user = new(); }
    }
    private void SaveUserData()
    {
        try { Directory.CreateDirectory(Path.GetDirectoryName(_userPath)!); var tmp = _userPath + ".tmp"; File.WriteAllText(tmp, JsonSerializer.Serialize(_user, new JsonSerializerOptions { WriteIndented = true })); File.Move(tmp, _userPath, true); }
        catch (Exception ex) { MessageBox.Show($"Lokale Nutzerdaten konnten nicht gespeichert werden: {ex.Message}", "Speicherhinweis", MessageBoxButton.OK, MessageBoxImage.Warning); }
    }
    private void PopulateFilters()
    {
        _updating = true;
        CategoryFilter.ItemsSource = new[] { "Alle Kategorien" }.Concat(_items.Select(i => i.Category).Distinct(StringComparer.CurrentCultureIgnoreCase).OrderBy(x => x, StringComparer.CurrentCultureIgnoreCase)).ToList(); CategoryFilter.SelectedIndex = 0;
        StatusFilter.ItemsSource = new[] { new StatusOption("Alle Status", null), new StatusOption("Verifiziert", "verified"), new StatusOption("Teilweise", "partial"), new StatusOption("Nicht gefunden", "not-found") }; StatusFilter.DisplayMemberPath = nameof(StatusOption.Label); StatusFilter.SelectedIndex = 0;
        GoalFilter.ItemsSource = new TaskGoal?[] { null }.Concat(_goals).ToList(); GoalFilter.SelectedIndex = 0;
        GlossaryFilter.ItemsSource = new GlossaryEntry?[] { null }.Concat(_glossary.OrderBy(g => g.Term)).ToList(); GlossaryFilter.DisplayMemberPath = nameof(GlossaryEntry.Term); GlossaryFilter.SelectedIndex = 0;
        _updating = false;
    }
    private sealed record StatusOption(string Label, string? Value);
    private void RefreshUserControls()
    {
        _updating = true;
        var collectionNames = new List<string> { "Alle Sammlungen" }.Concat(_user.Collections.Select(c => c.Name)).ToList();
        CollectionFilter.ItemsSource = collectionNames;
        CollectionFilter.SelectedItem = _user.ActiveCollection is not null && collectionNames.Contains(_user.ActiveCollection) ? _user.ActiveCollection : "Alle Sammlungen";
        _user.History = _user.History.Where(id => _items.Any(i => i.Id == id)).Distinct(StringComparer.Ordinal).Take(20).ToList();
        HistoryFilter.ItemsSource = new[] { "Zuletzt angesehen" }.Concat(_user.History.Select(id => _items.First(i => i.Id == id).Title)).ToList();
        HistoryFilter.SelectedIndex = 0;
        _updating = false;
        var hasCollection = CollectionFilter.SelectedItem is string name && _user.Collections.Any(c => c.Name == name);
        AddToCollectionButton.IsEnabled = hasCollection; CollectionItemButton.IsEnabled = hasCollection;
    }
    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e) { if (!_updating) RefreshList(); }
    private void Filter_Changed(object sender, RoutedEventArgs e) { if (IsInitialized && !_updating) RefreshList(); }
    private void Filter_Changed(object sender, SelectionChangedEventArgs e) { if (IsInitialized && !_updating) RefreshList(); }
    private void RefreshList()
    {
        if (ItemsList is null) return;
        var selectedId = (ItemsList.SelectedItem as CompanionItem)?.Id;
        var tokens = SearchBox.Text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var goal = GoalFilter.SelectedItem as TaskGoal;
        var collectionName = CollectionFilter.SelectedItem as string;
        var collection = _user.Collections.FirstOrDefault(c => c.Name == collectionName);
        var glossary = GlossaryFilter.SelectedItem as GlossaryEntry;
        var goalMatches = GoalMatchesSearch(tokens);
        var goalIds = goal is null ? goalMatches : goal.ItemIds.ToHashSet(StringComparer.Ordinal);
        var filtered = _items.Where(item =>
            (StudioModeButton.IsChecked != true || item.ItemType != "legend") &&
            (FavoritesOnlyBox.IsChecked != true || _user.Favorites.Contains(item.Id)) &&
            (collection is null || collection.ItemIds.Contains(item.Id)) &&
            (goalIds is null || goalIds.Contains(item.Id)) &&
            (glossary is null || glossary.RelatedItemIds.Contains(item.Id)) &&
            (CategoryFilter.SelectedItem is not string category || category == "Alle Kategorien" || string.Equals(item.Category, category, StringComparison.CurrentCultureIgnoreCase)) &&
            (StatusFilter.SelectedItem is not StatusOption status || status.Value is null || string.Equals(item.Manual.Status, status.Value, StringComparison.OrdinalIgnoreCase)) &&
            (tokens.Length == 0 || TokensMatch(item, tokens) || (goalMatches?.Contains(item.Id) == true)));
        var result = filtered.OrderBy(i => i.Category, StringComparer.CurrentCultureIgnoreCase).ThenBy(i => i.Title, StringComparer.CurrentCultureIgnoreCase).ToList();
        _updating = true; ItemsList.ItemsSource = result; CountText.Text = $"{result.Count} / {_items.Count}";
        ModeHint.Text = goal is not null ? $"Objectif : {goal.Title}" : collection is not null ? $"Liste : {collection.Name}" : glossary is not null ? $"Glossaire : {glossary.Term}" : StudioModeButton.IsChecked == true ? "Studio-Modus: Legenden ausgeblendet" : "Alle Eintragstypen";
        ItemsList.SelectedItem = result.FirstOrDefault(i => i.Id == selectedId) ?? result.FirstOrDefault(); _updating = false;
        ShowDetails(ItemsList.SelectedItem as CompanionItem);
    }
    private HashSet<string>? GoalMatchesSearch(string[] tokens)
    {
        if (tokens.Length == 0) return null;
        var matching = _goals.Where(g => tokens.All(t => (g.Title + " " + string.Join(" ", g.Aliases)).Contains(t, StringComparison.CurrentCultureIgnoreCase))).ToList();
        return matching.Count == 0 ? null : matching.SelectMany(g => g.ItemIds).ToHashSet(StringComparer.Ordinal);
    }
    private static bool TokensMatch(CompanionItem item, string[] tokens)
    {
        var haystack = string.Join(" ", item.Id, item.Title, item.Category, item.ItemType, item.Claim, item.Action, string.Join(" ", item.KeyRepresentations), string.Join(" ", item.TaskGoals), item.Manual.Status, item.Manual.Section, item.Manual.Uncertainty, item.Manual.PagesText, item.Manual.ManualVersion, item.CheatsheetVersion, item.CheatsheetPage);
        return tokens.All(token => haystack.Contains(token, StringComparison.CurrentCultureIgnoreCase));
    }
    private void ItemsList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_updating) return;
        var item = ItemsList.SelectedItem as CompanionItem;
        if (item is not null && _displayedItem?.Id != item.Id) { _user.History.Remove(item.Id); _user.History.Insert(0, item.Id); _user.History = _user.History.Take(20).ToList(); SaveUserData(); RefreshUserControls(); }
        ShowDetails(item);
    }
    private void ShowDetails(CompanionItem? item)
    {
        _displayedItem = item;
        var glossary = GlossaryFilter.SelectedItem as GlossaryEntry;
        GlossaryDefinitionText.Text = glossary?.Definition ?? "";
        FavoriteButton.IsEnabled = item is not null;
        CollectionItemButton.IsEnabled = item is not null && SelectedCollection is not null;
        AddToCollectionButton.IsEnabled = SelectedCollection is not null;
        var inSelectedCollection = item is not null && SelectedCollection?.ItemIds.Contains(item.Id) == true;
        CollectionItemButton.Content = inSelectedCollection ? "✓ Dans la liste" : "＋ Liste";
        AddToCollectionButton.Content = inSelectedCollection ? "− retirer de la liste" : "＋ aktuelle Karte";
        if (item is null)
        {
            DetailType.Text = ""; DetailTitle.Text = glossary?.Term ?? "Keine passenden Einträge"; DetailMeta.Text = glossary?.Definition ?? "Suche anpassen oder Filter ändern.";
            DetailClaim.Text = DetailAction.Text = DetailReference.Text = DetailUncertainty.Text = DetailStatus.Text = ""; StepsList.ItemsSource = ControlsList.ItemsSource = null;
            ExpectedOutcomeText.Text = WhyText.Text = ""; RelatedGlossary.ItemsSource = null; ManualPagesLinks.Inlines.Clear(); FavoriteButton.Content = "☆ Favorit"; return;
        }
        DetailType.Text = $"{item.TypeLabel.ToUpperInvariant()}  ·  {item.Category.ToUpperInvariant()}"; DetailTitle.Text = item.Title;
        DetailMeta.Text = $"Cheatsheet {item.CheatsheetVersion} · Seite {item.CheatsheetPage} · Suchbegriffe: {string.Join(", ", item.Aliases.Take(5))}";
        DetailClaim.Text = item.Claim; DetailAction.Text = item.Action; StepsList.ItemsSource = item.Steps; ControlsList.ItemsSource = item.Controls;
        ExpectedOutcomeText.Text = item.ExpectedOutcome; WhyText.Text = item.WhyItWorks;
        DetailStatus.Text = item.StatusLabel; DetailReference.Text = $"Manual {item.Manual.ManualVersion} · gedruckte Seiten {item.Manual.PagesText}\n{item.Manual.Section}";
        DetailUncertainty.Text = item.Manual.Uncertainty; FavoriteButton.Content = _user.Favorites.Contains(item.Id) ? "★ Favorit" : "☆ Favorit";
        var termIds = item.Id switch { "legend-plocks" => new[] { "parameter_lock" }, "legend-trigs" => new[] { "trig", "note_trig", "lock_trig" }, _ => Array.Empty<string>() };
        RelatedGlossary.ItemsSource = _glossary.Where(g => g.RelatedItemIds.Contains(item.Id) || termIds.Contains(g.Id)).ToList();
        ManualPagesLinks.Inlines.Clear();
        if (item.Manual.PrintedPages.Count == 0) ManualPagesLinks.Inlines.Add(new Run("Keine anklickbaren Manualseiten verzeichnet."));
        else { ManualPagesLinks.Inlines.Add(new Run("PDF-Seite öffnen (gedruckte Seitenzahl): ")); for (var n=0;n<item.Manual.PrintedPages.Count;n++) { if(n>0) ManualPagesLinks.Inlines.Add(new Run(", ")); var page=item.Manual.PrintedPages[n]; var link=new Hyperlink(new Run(page.ToString())) { ToolTip=$"Lokales OS 1.17-PDF auf Seite {page} öffnen (gedruckte Seite = PDF-Seite im geprüften Handbuch)" }; link.Click += (_,_)=>OpenManualReference(page,item.Manual.Section); ManualPagesLinks.Inlines.Add(link); } }
    }
    private void OpenManualReference(int printedPage, string section)
    {
        var manualPath = Path.Combine(AppContext.BaseDirectory, "Data", "DigitaktII_User_Manual_OS1.17.pdf");
        var savedPathFile = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DigitaktIICompanion", "manual-path.txt");
        if (!File.Exists(manualPath)) { try { var saved=File.Exists(savedPathFile)?File.ReadAllText(savedPathFile).Trim():""; if(File.Exists(saved)) manualPath=saved; } catch { } }
        if (!File.Exists(manualPath))
        {
            var dialog=new OpenFileDialog { Title="Digitakt II OS 1.17-Manual auswählen", Filter="PDF-Dateien (*.pdf)|*.pdf", CheckFileExists=true, Multiselect=false };
            if(dialog.ShowDialog(this)!=true) { MessageBox.Show($"Gedruckte Seite {printedPage} · {section}\n\nKein lokales Manual ausgewählt. Es wird kein externer Link geöffnet.","Manual-PDF nicht verfügbar",MessageBoxButton.OK,MessageBoxImage.Information); return; }
            manualPath=dialog.FileName; try { Directory.CreateDirectory(Path.GetDirectoryName(savedPathFile)!); File.WriteAllText(savedPathFile,manualPath); } catch { }
        }
        try { Process.Start(new ProcessStartInfo { FileName=new Uri(Path.GetFullPath(manualPath)).AbsoluteUri+"#page="+printedPage, UseShellExecute=true }); }
        catch(Exception ex) { MessageBox.Show($"Manual-PDF konnte nicht geöffnet werden.\nGedruckte Seite / erwartete PDF-Seite {printedPage} · {section}\n{ex.Message}","Manual konnte nicht geöffnet werden",MessageBoxButton.OK,MessageBoxImage.Warning); }
    }
    private void FavoriteButton_Click(object sender, RoutedEventArgs e)
    {
        if (_displayedItem is not { } item) return;
        if (!_user.Favorites.Add(item.Id)) _user.Favorites.Remove(item.Id);
        SaveUserData(); ShowDetails(item); if (FavoritesOnlyBox.IsChecked == true) RefreshList();
    }
    private string? AskText(string title, string prompt, string initial = "")
    {
        var dlg=new Window { Title=title, Width=380, MinHeight=170, SizeToContent=SizeToContent.Height, WindowStartupLocation=WindowStartupLocation.CenterOwner, Owner=this, ResizeMode=ResizeMode.NoResize, Background=(System.Windows.Media.Brush)new System.Windows.Media.BrushConverter().ConvertFromString("#192331")!, Foreground=(System.Windows.Media.Brush)new System.Windows.Media.BrushConverter().ConvertFromString("#F2F5F8")!, FontFamily=FontFamily, ShowInTaskbar=false };
        dlg.Resources.MergedDictionaries.Add(Resources);
        var panel=new StackPanel { Margin=new Thickness(14) }; panel.Children.Add(new TextBlock { Text=prompt, Foreground=(System.Windows.Media.Brush)new System.Windows.Media.BrushConverter().ConvertFromString("#F2F5F8")!, Margin=new Thickness(0,0,0,8), TextWrapping=TextWrapping.Wrap });
        var box=new TextBox { Text=initial, Margin=new Thickness(0,0,0,10), Height=37 }; panel.Children.Add(box); var buttons=new StackPanel { Orientation=Orientation.Horizontal, HorizontalAlignment=HorizontalAlignment.Right };
        var ok=new Button { Content="OK", IsDefault=true, Margin=new Thickness(0,0,6,0) }; var cancel=new Button { Content="Abbrechen", IsCancel=true }; ok.Click += (_,_)=>dlg.DialogResult=true; buttons.Children.Add(ok); buttons.Children.Add(cancel); panel.Children.Add(buttons); dlg.Content=panel; return dlg.ShowDialog()==true && !string.IsNullOrWhiteSpace(box.Text) ? box.Text.Trim() : null;
    }
    private FavoriteCollection? SelectedCollection => _user.Collections.FirstOrDefault(c=>c.Name==(CollectionFilter.SelectedItem as string));
    private void CreateCollection_Click(object sender,RoutedEventArgs e)
    {
        var name=AskText("Neue Sammlung","Name der Favoritenliste:"); if(name is null)return;
        if(_user.Collections.Any(c=>string.Equals(c.Name,name,StringComparison.OrdinalIgnoreCase))) { MessageBox.Show("Eine Liste mit diesem Namen existiert bereits."); return; }
        _user.Collections.Add(new FavoriteCollection{Name=name}); _user.ActiveCollection=name; SaveUserData(); RefreshUserControls(); RefreshList();
    }
    private void RenameCollection_Click(object sender,RoutedEventArgs e)
    {
        var old=SelectedCollection; if(old is null)return; var name=AskText("Sammlung umbenennen","Neuer Name:",old.Name); if(name is null)return;
        if(_user.Collections.Any(c=>c!=old&&string.Equals(c.Name,name,StringComparison.OrdinalIgnoreCase))) { MessageBox.Show("Eine Liste mit diesem Namen existiert bereits."); return; }
        var previous=old.Name; old.Name=name; if(_user.ActiveCollection==previous)_user.ActiveCollection=name; SaveUserData(); RefreshUserControls(); RefreshList();
    }
    private void DeleteCollection_Click(object sender,RoutedEventArgs e)
    {
        var collection=SelectedCollection; if(collection is null)return; if(MessageBox.Show($"Liste ‚{collection.Name}‘ löschen? Die globalen Favoriten bleiben erhalten.","Liste löschen",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
        _user.Collections.Remove(collection); _user.ActiveCollection=null; SaveUserData(); RefreshUserControls(); RefreshList();
    }
    private void AddToCollection_Click(object sender,RoutedEventArgs e)
    {
        var collection=SelectedCollection; if(collection is null||_displayedItem is not { } item)return;
        if(!collection.ItemIds.Remove(item.Id)) collection.ItemIds.Add(item.Id);
        SaveUserData(); RefreshList();
    }
    private void CollectionFilter_Changed(object sender,SelectionChangedEventArgs e)
    {
        if(_updating||!IsInitialized)return; _user.ActiveCollection=SelectedCollection?.Name; SaveUserData(); RefreshList();
        var enabled=SelectedCollection is not null; AddToCollectionButton.IsEnabled=CollectionItemButton.IsEnabled=enabled&&_displayedItem is not null;
    }
    private void HistoryFilter_Changed(object sender,SelectionChangedEventArgs e)
    {
        if(_updating||HistoryFilter.SelectedIndex<=0)return;
        // Store stable item IDs in local history; titles are presentation and may not be unique in future data.
        var historyIndex=HistoryFilter.SelectedIndex-1;
        if(historyIndex<0||historyIndex>=_user.History.Count)return;
        var historyId=_user.History[historyIndex];
        var item=_items.FirstOrDefault(i=>i.Id==historyId);
        if(item is null)return;
        // History navigation must not silently fail because the target is hidden by active filters.
        _updating=true;
        SearchBox.Clear(); FavoritesOnlyBox.IsChecked=false; StudioModeButton.IsChecked=false;
        CategoryFilter.SelectedIndex=0; StatusFilter.SelectedIndex=0; GoalFilter.SelectedIndex=0;
        GlossaryFilter.SelectedIndex=0; CollectionFilter.SelectedIndex=0;
        _updating=false;
        _user.ActiveCollection=null; SaveUserData();
        RefreshList();
        ItemsList.SelectedItem=item; ItemsList.ScrollIntoView(item);
    }
    private void ClearHistory_Click(object sender,RoutedEventArgs e) { _user.History.Clear(); SaveUserData(); RefreshUserControls(); }
    private void GlossaryFilter_Changed(object sender,SelectionChangedEventArgs e) { if(IsInitialized&&!_updating) RefreshList(); }
    private void GlossaryLink_Click(object sender,RoutedEventArgs e)
    {
        if(sender is Button { Tag: GlossaryEntry entry }) { _updating=true; GlossaryFilter.SelectedItem=entry; _updating=false; RefreshList(); }
    }
}
