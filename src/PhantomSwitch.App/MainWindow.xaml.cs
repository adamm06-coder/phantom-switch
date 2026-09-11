using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using PhantomSwitch.Core;

namespace PhantomSwitch.App;

public sealed class SessionWorkspace(Session session)
{
    public Session Session { get; } = session;
    public string Original { get; set; } = "";
    public string Response { get; set; } = "";
    public string Label => Session.Name + (Session.Dirty ? " *" : "") + (Session.IsSaved ? "" : " · temporary");
}
public partial class MainWindow : Window
{
    private readonly SessionStore store;
    private readonly IUserInteraction interaction;
    private readonly IClipboardWriter clipboard;
    private readonly List<SessionWorkspace> workspaces = [];
    private SessionWorkspace current = null!;
    private bool loading;
    private ProtectionResult? protection;
    private RestorationResult? restoration;
    private List<Suggestion> pending = [];
    public Session ActiveSession => current.Session;
    public MainWindow(SessionStore store, IUserInteraction? interaction = null, IClipboardWriter? clipboard = null)
    {
        this.store = store; this.interaction = interaction ?? new UserInteraction(); this.clipboard = clipboard ?? new SystemClipboardWriter();
        InitializeComponent();
        CategoryPicker.ItemsSource = Enum.GetValues<Category>(); CategoryPicker.SelectedItem = Category.PERSON;
        AddWorkspace(new Session());
        SaveButton.IsEnabled = store.Available;
        if (!store.Available) Status.Text = "Secure saving is unavailable. Temporary sessions remain usable; no plaintext fallback is used.";
        Closing += OnClosing;
        Bind(Key.N, () => New_Click(this, new RoutedEventArgs())); Bind(Key.S, () => Save_Click(this, new RoutedEventArgs()));
        Bind(Key.O, () => Reopen_Click(this, new RoutedEventArgs()));
        // Also guard ordinary Ctrl+C / context-menu Copy in the previews, not only the buttons.
        ProtectedPreview.CommandBindings.Add(new CommandBinding(ApplicationCommands.Copy, (_, e) => { CopyProtection(true); e.Handled = true; }, (_, e) => { e.CanExecute = protection?.CanCopy == true && ProtectedPreview.SelectionLength > 0; e.Handled = true; }));
        RestoredPreview.CommandBindings.Add(new CommandBinding(ApplicationCommands.Copy, (_, e) => { CopyRestoration(true); e.Handled = true; }, (_, e) => { e.CanExecute = restoration != null && RestoredPreview.SelectionLength > 0; e.Handled = true; }));
    }
    private void Bind(Key key, Action action)
    {
        var command = new RoutedCommand(); InputBindings.Add(new KeyBinding(command, new KeyGesture(key, ModifierKeys.Control)));
        CommandBindings.Add(new CommandBinding(command, (_, _) => action()));
    }
    private void Run(Action action)
    {
        try { action(); }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Never display/log arbitrary exception payloads that might contain pasted content.
            string message = ex is InvalidOperationException or System.IO.IOException ? ex.Message : "The operation could not finish. No plaintext fallback was used. Check the selected session and try again.";
            interaction.Inform(this, message); Status.Text = "Action did not finish. Your current text remains in memory.";
        }
    }
    private void AddWorkspace(Session session)
    {
        var workspace = new SessionWorkspace(session); workspaces.Add(workspace); SwitchTo(workspace);
    }
    private void SwitchTo(SessionWorkspace workspace)
    {
        loading = true;
        current = workspace;
        Original.Text = workspace.Original; Response.Text = workspace.Response;
        ValueInput.Clear(); CanonicalInput.Clear(); pending.Clear(); Suggestions.ItemsSource = null;
        loading = false; Refresh(); InvalidateRestoration();
    }
    private void Refresh()
    {
        loading = true;
        SessionPicker.ItemsSource = null; SessionPicker.ItemsSource = workspaces; SessionPicker.SelectedItem = current;
        var selected = Mappings.SelectedItem as Entity;
        Mappings.ItemsSource = null; Mappings.ItemsSource = ActiveSession.Entities; Mappings.SelectedItem = selected;
        loading = false;
        string state = ActiveSession.IsSaved ? (ActiveSession.Dirty ? "Saved dictionary · unsaved mapping changes" : "Saved dictionary") : "Temporary session · dictionary stays in memory until saved";
        SessionState.Text = state + "  |  Prompt and response text are never saved.";
        RestoreSession.Text = $"Active session: {ActiveSession.Name}  ·  {ActiveSession.Namespace[..8]}";
        DeleteButton.IsEnabled = true;
        RecomputeProtection(); UpdateMapping(); UpdateSuggestionButtons();
    }
    private void RecomputeProtection()
    {
        protection = null; CopyProtectedButton.IsEnabled = false; ProtectedPreview.Clear();
        try
        {
            protection = Engine.Protect(Original.Text, ActiveSession); ProtectedPreview.Text = protection.Text;
            CopyProtectedButton.IsEnabled = protection.CanCopy && Original.Text.Length > 0;
            ProtectionState.Text = protection.CanCopy ? $"{protection.Count} occurrence(s) replaced · {protection.Tokens.Count} distinct entity/entities" : $"{protection.ReservedCount} reserved or modified Phantom Switch token(s) already in the original. They remain unchanged. Remove them before copying protected text.";
        }
        catch { ProtectionState.Text = "Preview could not be computed. Copying is disabled; shorten the text and try again."; }
    }
    private void InvalidateRestoration()
    {
        restoration = null; RestoredPreview.Clear(); CopyRestoredButton.IsEnabled = false;
        RestorationState.Text = "Preview this response with the active session before copying.";
    }
    private void Original_Changed(object sender, TextChangedEventArgs e)
    {
        if (loading || current == null) return;
        current.Original = Original.Text; pending.Clear(); Suggestions.ItemsSource = null; UpdateSuggestionButtons(); RecomputeProtection();
    }
    private void Response_Changed(object sender, TextChangedEventArgs e)
    {
        if (loading || current == null) return;
        current.Response = Response.Text; InvalidateRestoration();
    }
    private void Session_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (!loading && SessionPicker.SelectedItem is SessionWorkspace workspace && workspace != current) SwitchTo(workspace);
    }
    private void View_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (e.Source == Views && current != null && Views.SelectedItem == RestoreTab)
            Status.Text = "Restore with the same session used to protect the prompt. Unknown or changed placeholders stay visible.";
    }
    private void New_Click(object sender, RoutedEventArgs e) { AddWorkspace(new Session($"Session {workspaces.Count + 1}")); Status.Text = "New temporary session. Other open sessions remain in memory."; Original.Focus(); }
    private void Rename_Click(object sender, RoutedEventArgs e) => Run(() => { var name = interaction.AskText(this, "Rename session", ActiveSession.Name); if (name != null) { ActiveSession.Rename(name); Refresh(); } });
    private void Save_Click(object sender, RoutedEventArgs e) => Run(() =>
    {
        store.Save(ActiveSession); Refresh(); Status.Text = "Dictionary saved with Windows account protection. Prompt and response text were not saved.";
    });
    private void Reopen_Click(object sender, RoutedEventArgs e) => Run(() =>
    {
        var choice = interaction.PickSaved(this, store.List()); if (choice == null) return;
        var existing = workspaces.FirstOrDefault(w => w.Session.Id == choice.Value.Id);
        if (existing != null && !choice.Value.Backup) { SwitchTo(existing); Status.Text = "This dictionary is already open. Showing its in-memory session."; return; }
        if (existing != null && !ConfirmDiscard([existing])) return;
        var loaded = store.Load(choice.Value.Id, choice.Value.Backup);
        if (existing != null) workspaces.Remove(existing);
        AddWorkspace(loaded); Status.Text = choice.Value.Backup ? "Previous-save backup opened. Review its mappings, then save explicitly to recover it." : "Dictionary reopened. Paste a prompt or response to continue.";
    });
    private bool ConfirmDiscard(IEnumerable<SessionWorkspace> closing)
    {
        var sessions = closing.ToList();
        if (!sessions.Any(w => w.Session.Dirty || (!w.Session.IsSaved && w.Session.Entities.Count > 0) || w.Original.Length > 0 || w.Response.Length > 0)) return true;
        return interaction.Confirm(this, "Close and discard unsaved work? Temporary mappings and unsaved dictionary changes will be lost. Prompt and response text will be discarded even for saved sessions. Cancel to save a dictionary or copy text first.");
    }
    private void CloseSession_Click(object sender, RoutedEventArgs e)
    {
        if (!ConfirmDiscard([current])) return;
        workspaces.Remove(current);
        if (workspaces.Count == 0) AddWorkspace(new Session()); else SwitchTo(workspaces[0]);
        Status.Text = "Session closed. Its text buffers were discarded; any explicitly saved dictionary remains on disk.";
    }
    private void OnClosing(object? sender, CancelEventArgs e) { if (!ConfirmDiscard(workspaces)) e.Cancel = true; }
    private void Delete_Click(object sender, RoutedEventArgs e) => Run(() =>
    {
        var target = interaction.PickSaved(this, store.List(), deleting: true); if (target == null) return;
        if (!interaction.Confirm(this, "Delete this saved dictionary, its previous-save backup, and close this session? Unsaved work will also be discarded. Future restoration through this dictionary will no longer be available. This does not guarantee forensic erasure or remove external backups.")) return;
        store.Delete(target.Value.Id);
        var open = workspaces.FirstOrDefault(w => w.Session.Id == target.Value.Id);
        if (open != null) { workspaces.Remove(open); if (workspaces.Count == 0) AddWorkspace(new Session()); else if (open == current) SwitchTo(workspaces[0]); }
        Status.Text = "Saved dictionary and its local backup deleted.";
    });
    private void SelectValue_Click(object sender, RoutedEventArgs e)
    {
        if (Original.SelectionLength == 0) { Status.Text = "Select text in the original editor, or type an exact value in the review panel."; ValueInput.Focus(); return; }
        ValueInput.Text = Original.SelectedText; ValueInput.Focus(); Status.Text = "Choose a category, then add a new entity or explicitly add this spelling as an alias.";
    }
    private MatchMode SelectedMode => ExactMatch.IsChecked == true ? MatchMode.ExactSubstring : MatchMode.WholeValue;
    private void Add_Click(object sender, RoutedEventArgs e) => Run(() =>
    {
        var entity = ActiveSession.Register(ValueInput.Text, (Category)CategoryPicker.SelectedItem, SelectedMode);
        ChangedMapping(entity); ValueInput.Clear(); Status.Text = "Value approved. Its matching occurrences now appear in the protected preview.";
    });
    private void Alias_Click(object sender, RoutedEventArgs e) => Run(() =>
    {
        if (Mappings.SelectedItem is not Entity entity) return;
        ActiveSession.Register(ValueInput.Text, entity.Category, SelectedMode, entity); ChangedMapping(entity); ValueInput.Clear();
        Status.Text = "Alias explicitly grouped. Every spelling restores to the entity’s canonical value.";
    });
    private void Pause_Click(object sender, RoutedEventArgs e) => Run(() => { if (Mappings.SelectedItem is Entity entity) { ActiveSession.Toggle(entity); ChangedMapping(entity); } });
    private void Canonical_Click(object sender, RoutedEventArgs e) => Run(() => { if (Mappings.SelectedItem is Entity entity) { ActiveSession.SetCanonical(entity, CanonicalInput.Text); ChangedMapping(entity); } });
    private void ChangedMapping(Entity? select = null)
    {
        Refresh(); if (select != null) Mappings.SelectedItem = select; InvalidateRestoration();
        pending.RemoveAll(s => ActiveSession.Entities.Any(e => e.Enabled && e.Aliases.Any(a => a.Value == s.Value))); RefreshSuggestions();
    }
    private void Mapping_Changed(object sender, SelectionChangedEventArgs e) { if (!loading) UpdateMapping(); }
    private void UpdateMapping()
    {
        var entity = Mappings.SelectedItem as Entity;
        AliasButton.IsEnabled = PauseButton.IsEnabled = entity != null;
        CanonicalButton.IsEnabled = CanonicalInput.IsEnabled = entity != null && !entity.Exported;
        CanonicalInput.Text = entity?.Canonical ?? "";
        MappingDetail.Text = entity == null ? "Select an entity to review its spellings and restoration value." : entity.Token + "\nSpellings: " + string.Join("; ", entity.Aliases.Select(a => a.Value + (a.Mode == MatchMode.ExactSubstring ? " [substring]" : " [word boundary]"))) + (entity.Exported ? "\nRestoration value locked after copying, saving, or reopening." : "");
    }
    private void Scan_Click(object sender, RoutedEventArgs e) => Run(() =>
    {
        pending = Detector.Scan(Original.Text).Where(s => !ActiveSession.Entities.Any(e => e.Enabled && e.Aliases.Any(a => a.Value == s.Value))).ToList();
        RefreshSuggestions(); Status.Text = $"{pending.Count} suggestion(s) to review. Scanning can miss sensitive details; manual tagging is always available.";
    });
    private void RefreshSuggestions() { Suggestions.ItemsSource = null; Suggestions.ItemsSource = pending; UpdateSuggestionButtons(); }
    private void UpdateSuggestionButtons()
    {
        ApproveButton.IsEnabled = RejectButton.IsEnabled = Suggestions.SelectedItem != null;
        ApproveAllButton.IsEnabled = pending.Count > 0;
    }
    private void Suggestion_Changed(object sender, SelectionChangedEventArgs e)
    {
        UpdateSuggestionButtons();
        if (Suggestions.SelectedItem is Suggestion s) { Original.Select(s.Start, s.Length); Original.ScrollToLine(Original.GetLineIndexFromCharacterIndex(s.Start)); Original.IsInactiveSelectionHighlightEnabled = true; ValueInput.Text = s.Value; CategoryPicker.SelectedItem = s.Category; }
    }
    private void Approve_Click(object sender, RoutedEventArgs e) => Run(() =>
    {
        if (Suggestions.SelectedItem is Suggestion s) { var entity = ActiveSession.Register(s.Value, s.Category); pending.Remove(s); ChangedMapping(entity); }
    });
    private void Reject_Click(object sender, RoutedEventArgs e) { if (Suggestions.SelectedItem is Suggestion s) { pending.Remove(s); RefreshSuggestions(); Status.Text = "Suggestion rejected for this scan. You can rescan after editing."; } }
    private void ApproveAll_Click(object sender, RoutedEventArgs e) => Run(() =>
    {
        try { foreach (var s in pending.ToArray()) { ActiveSession.Register(s.Value, s.Category); pending.Remove(s); } }
        finally { ChangedMapping(); }
        Status.Text = "All shown suggestions explicitly approved. Review the protected preview before copying.";
    });
    private void CopyProtected_Click(object sender, RoutedEventArgs e) => CopyProtection(false);
    private void CopyProtection(bool selection) => Run(() =>
    {
        // Compute synchronously at the copy boundary as well as on each edit.
        int start = ProtectedPreview.SelectionStart, length = ProtectedPreview.SelectionLength;
        RecomputeProtection();
        if (protection?.CanCopy != true || Original.Text.Length == 0) return;
        string text = selection ? protection.Text.Substring(start, Math.Min(length, protection.Text.Length - start)) : protection.Text;
        if (text.Length == 0) return;
        ActiveSession.MarkExported(protection.Tokens); // conservative lock even if clipboard is busy
        try { clipboard.SetText(text); Status.Text = "Protected text copied. Your operating system and receiving application can access clipboard contents."; }
        finally { Refresh(); }
    });
    private void PreviewRestore_Click(object sender, RoutedEventArgs e) => Run(() =>
    {
        InvalidateRestoration(); restoration = Engine.Restore(Response.Text, ActiveSession);
        RestoredPreview.Text = restoration.Text; CopyRestoredButton.IsEnabled = Response.Text.Length > 0;
        RestorationState.Text = $"{restoration.Restored} occurrence(s) restored · {restoration.Suspicious} suspicious or unknown token(s) remain." + (restoration.Warnings.Count > 0 ? "\n" + string.Join("\n", restoration.Warnings) : "");
    });
    private void CopyRestored_Click(object sender, RoutedEventArgs e) => CopyRestoration(false);
    private void CopyRestoration(bool selection) => Run(() =>
    {
        if (restoration == null) return;
        string text = selection ? RestoredPreview.SelectedText : restoration.Text;
        if (text.Length == 0) return;
        clipboard.SetText(text); Status.Text = "Restored text copied. It contains the restored details; review before sharing.";
    });
    private void Help_Click(object sender, RoutedEventArgs e) => interaction.Inform(this,
        "PROTECT\nPaste plain text, select sensitive values or scan, then approve replacements. Add spelling variations explicitly as aliases. All aliases restore to their canonical value. Review before copying. Details that remain may still identify someone.\n\nRESTORE\nChoose the same session, paste the external response, and preview restoration. Changed or unknown tokens stay unchanged. Restoration does not verify accuracy or meaning.\n\nSESSIONS\nNew sessions and text buffers stay in app memory. Save explicitly to encrypt only the dictionary and its name with Windows account protection. Saved dictionaries lock restoration values. Paused mappings still restore. Closing discards temporary data; saved changes need another Save. Reopen can recover a previous-save backup. Delete saved lets you choose a dictionary, including an unreadable one.\n\nPRIVACY\nNo application network calls, telemetry, remote assets, automatic updates, or clipboard monitoring. Clipboard access occurs on explicit actions. Temporary data is not intentionally written by the app. Saving never includes prompt or response text. Encryption cannot protect against malware running as you, operating-system paging, clipboard history, or external backups. Deletion is not forensic erasure.\n\nKEYBOARD\nCtrl+N new · Ctrl+S save · Ctrl+O reopen · Ctrl+Tab switch view · Tab/Shift+Tab navigate · Alt shows access keys. Use ordinary copy/paste in editors.\n\nLIMITS\n100,000 characters per text editor. Detection uses formats and limited title/name or organization-suffix cues; it misses many names and addresses. Manually protect anything it misses. Dates and numbers are not replaced without approval.");
}
