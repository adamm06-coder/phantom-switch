using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using PhantomSwitch.App;
using PhantomSwitch.Core;

namespace PhantomSwitch.Tests;

internal static class Program
{
    private static int passed, failed;
    private static string root = "";
    [STAThread] public static int Main(string[] args)
    {
        root = Path.GetFullPath(args.FirstOrDefault() ?? Path.Combine(Path.GetTempPath(), "PhantomSwitch-tests-" + Guid.NewGuid().ToString("N")));
        Directory.CreateDirectory(root);
        if (args.Contains("--guide-only"))
        {
            var guideApp = new PhantomSwitch.App.App(); guideApp.InitializeComponent(); guideApp.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            CreateGuideImages(); guideApp.Shutdown(); return 0;
        }
        Test("Repeated values, distinct entities, acceptance example and round trip", () =>
        {
            var s = new Session(); var person = s.Register("Sarah Chen", Category.PERSON); var org = s.Register("Northstar Manufacturing", Category.ORGANIZATION); var email = s.Register("sarah@example.com", Category.EMAIL);
            string original = "Draft an update to Sarah Chen at Northstar Manufacturing. The project budget is $25,000. Contact Sarah Chen at sarah@example.com.";
            var p = Engine.Protect(original, s); Equal(4, p.Count); Equal(3, p.Tokens.Count); True(p.Text.Contains("$25,000"));
            Equal($"Draft an update to {person.Token} at {org.Token}. The project budget is $25,000. Contact {person.Token} at {email.Token}.", p.Text);
            Equal(original, Engine.Restore(p.Text, s).Text); Equal(person, s.Register("Sarah Chen", Category.PERSON));
        });
        Test("Overlapping values prefer longest match", () => { var s = new Session(); var a = s.Register("Sarah", Category.PERSON); var b = s.Register("Sarah Chen", Category.PERSON); Equal(b.Token + " " + a.Token, Engine.Protect("Sarah Chen Sarah", s).Text); });
        Test("Word boundaries and deliberate substring mode", () => { var s = new Session(); var a = s.Register("Ann", Category.PERSON); Equal("Annual " + a.Token + " Ann2 _Ann Ann_", Engine.Protect("Annual Ann Ann2 _Ann Ann_", s).Text); var t = new Session(); var b = t.Register("123", Category.IDENTIFIER, MatchMode.ExactSubstring); Equal("X" + b.Token + "Z", Engine.Protect("X123Z", t).Text); });
        Test("Case sensitive; explicit aliases and canonical restoration", () => { var s = new Session(); var e = s.Register("Sarah Chen", Category.PERSON); Equal("sarah chen", Engine.Protect("sarah chen", s).Text); s.Register("SARAH", Category.PERSON, aliasOf: e); s.SetCanonical(e, "Sarah Chen"); Equal("Sarah Chen / Sarah Chen", Engine.Restore(Engine.Protect("Sarah Chen / SARAH", s).Text, s).Text); });
        Test("Unicode, apostrophes, combining marks, punctuation and multiline", () => { var s = new Session(); s.Register("Zoë O’Neil", Category.PERSON); s.Register("李明", Category.PERSON); s.Register("Jose\u0301", Category.PERSON); const string original = "‘Zoë O’Neil’,\r\n李明\tJose\u0301! 👋"; Equal(original, Engine.Restore(Engine.Protect(original, s).Text, s).Text); var t = new Session(); t.Register("李", Category.PERSON); Equal("李明", Engine.Protect("李明", t).Text); });
        Test("Unapproved numbers and dates unchanged", () => { var s = new Session(); const string input = "$25,000 123456789 2026-09-10 42 kg"; Equal(input, Engine.Protect(input, s).Text); Equal(0, Detector.Scan(input).Count); s.Register("42", Category.NUMBER); True(!Engine.Protect(input, s).Text.Contains("42 kg")); });
        Test("Stable namespaces and reuse across prompts", () => { var s = new Session(); var t = new Session(); True(s.Id != t.Id && s.Namespace != t.Namespace); var e = s.Register("Ann", Category.PERSON); Equal(e.Token, Engine.Protect("Ann", s).Text); Equal("Dear " + e.Token, Engine.Protect("Dear Ann", s).Text); });
        Test("Conflicting aliases and matching modes rejected", () => { var s = new Session(); var a = s.Register("Ann", Category.PERSON); s.Register("Anne", Category.PERSON); Throws<InvalidOperationException>(() => s.Register("Anne", Category.PERSON, aliasOf: a)); Throws<InvalidOperationException>(() => s.Register("Ann", Category.PERSON, MatchMode.ExactSubstring)); });
        Test("Issued canonical values locked; paused mappings still restore", () => { var s = new Session(); var a = s.Register("Ann", Category.PERSON); s.MarkExported([a.Token]); Throws<InvalidOperationException>(() => s.SetCanonical(a, "Anne")); s.Toggle(a); Equal("Ann", Engine.Protect("Ann", s).Text); Equal("Ann", Engine.Restore(a.Token, s).Text); var b = s.Register("Beth", Category.PERSON); True(b.Token != a.Token); });
        Test("Reserved input preserved, flagged and copy blocked", () => { var s = new Session(); s.Register("PS", Category.CUSTOM, MatchMode.ExactSubstring); var token = "[[PS_ABC_PERSON_001]]"; var p = Engine.Protect(token, s); Equal(token, p.Text); Equal(1, p.ReservedCount); True(!p.CanCopy); Throws<InvalidOperationException>(() => s.Register(token, Category.CUSTOM)); });
        Test("Nonrecursive generated placeholders and canonical values", () => { var s = new Session(); var a = s.Register("Sarah", Category.PERSON); s.Register("PS", Category.CUSTOM, MatchMode.ExactSubstring); Equal(a.Token, Engine.Protect("Sarah", s).Text); var b = s.Register("Beth", Category.PERSON); s.SetCanonical(b, "Sarah"); Equal("Sarah", Engine.Restore(b.Token, s).Text); });
        Test("Unknown, wrong-session, altered and malformed tokens stay visible", () =>
        {
            var s = new Session(); var a = s.Register("Ann", Category.PERSON); var other = new Session().Register("Beth", Category.PERSON);
            string unknown = a.Token.Replace("001", "999"); string lower = a.Token.ToLowerInvariant(); string broken = a.Token[..^2];
            string input = a.Token + " " + unknown + " " + other.Token + " " + lower + "\n" + broken;
            var r = Engine.Restore(input, s); Equal(1, r.Restored); Equal(4, r.Suspicious); Equal(1, r.Foreign); True(r.Text.Contains(unknown) && r.Text.Contains(lower) && r.Text.EndsWith(broken));
        });
        Test("Adjacent placeholders and unrelated text preserved", () => { var s = new Session(); var a = s.Register("Ann", Category.PERSON); Equal("AnnAnn\r\n <script>alert(1)</script>", Engine.Restore(a.Token + a.Token + "\r\n <script>alert(1)</script>", s).Text); });
        Test("Extra brackets and incomplete marker never trigger guessed restoration", () => { var s = new Session(); var a = s.Register("Ann", Category.PERSON); string input = "[" + a.Token + "] [[PS]] [[PS"; var r = Engine.Restore(input, s); Equal(0, r.Restored); Equal(3, r.Suspicious); Equal(input, r.Text); });
        Test("Detection formats, contextual identifiers, limited name cues", () =>
        {
            var suggestions = Detector.Scan("Contact: Sarah Chen\nNorthstar Manufacturing\nsarah@example.com\n+1 (937) 555-0142\nAccount number: AB-77821\nBudget: 25000\n2026-09-10\nRandom capitalized Word");
            foreach (var c in new[] { Category.PERSON, Category.ORGANIZATION, Category.EMAIL, Category.PHONE, Category.IDENTIFIER }) True(suggestions.Any(s => s.Category == c), c.ToString());
            True(!suggestions.Any(s => s.Value.Contains("25000") || s.Value.Contains("2026") || s.Value.Contains("Random")));
        });
        Test("Temporary core sessions and secure-storage probe never create files", () => { string path = Path.Combine(root, "never-created"); var store = new SessionStore(path); var s = new Session(); s.Register("Synthetic Private Value", Category.CUSTOM); Engine.Protect("Synthetic Private Value", s); Engine.Restore("response", s); store.List(); True(!Directory.Exists(path)); });
        Test("Unavailable secure storage disables saving without plaintext fallback", () => { string path = Path.Combine(root, "unavailable"); var store = new SessionStore(path, new BrokenProtector()); True(!store.Available); Throws<IOException>(() => store.Save(new Session())); True(!Directory.Exists(path)); });
        Test("Encryption failure after a successful probe creates no plaintext", () => { string path = Path.Combine(root, "late-failure"); var protector = new ToggleProtector(); var store = new SessionStore(path, protector); True(store.Available); protector.Fail = true; Throws<IOException>(() => store.Save(new Session())); True(!Directory.Exists(path)); });
        Test("Real Windows DPAPI saved/reopened mappings and encrypted metadata", () =>
        {
            var store = Store("roundtrip"); True(store.Available, "Windows DPAPI must be available"); var s = new Session("Synthetic Session Name"); var e = s.Register("Sarah Chen Private", Category.PERSON); s.Register("Sarah", Category.PERSON, aliasOf: e);
            store.Save(s); True(s.IsSaved && !s.Dirty); var reopened = store.Load(s.Id); Equal(e.Token, reopened.Entities[0].Token); Equal("Sarah Chen Private", Engine.Restore(e.Token, reopened).Text);
            True(!reopened.Dirty); Throws<InvalidOperationException>(() => reopened.SetCanonical(reopened.Entities[0], "Changed"));
            string file = Path.Combine(root, "roundtrip", s.Id.ToString("N") + ".psession"); var bytes = File.ReadAllBytes(file); True(!Encoding.UTF8.GetString(bytes).Contains("Sarah")); True(!Encoding.UTF8.GetString(bytes).Contains("Synthetic Session Name"));
        });
        Test("Saved dictionary DTO excludes original and response text", () => { var s = new Session(); s.Register("Private", Category.CUSTOM); var json = System.Text.Json.JsonSerializer.Serialize(SessionSnapshot.From(s)); True(!json.Contains("Original") && !json.Contains("Response") && !json.Contains("Workspace")); });
        Test("Atomic second save and explicit previous-save recovery", () => { var store = Store("backup"); var s = new Session(); var first = s.Register("Ann", Category.PERSON); store.Save(s); s.Register("Beth", Category.PERSON); True(s.Dirty); store.Save(s); Equal(2, store.Load(s.Id).Entities.Count); var old = store.Load(s.Id, true); Equal(1, old.Entities.Count); Equal(first.Token, old.Entities[0].Token); True(old.Dirty); True(store.List()[0].HasBackup); });
        Test("Backup recovery supports maximum-length session names", () => { var store = Store("long-name"); var s = new Session(new string('A', 100)); store.Save(s); s.Register("Ann", Category.PERSON); store.Save(s); var recovered = store.Load(s.Id, true); True(recovered.Name.Length <= 100 && recovered.Dirty); });
        Test("Interrupted-write orphan does not replace the last valid dictionary", () => { var store = Store("interrupted"); var s = new Session(); s.Register("Ann", Category.PERSON); store.Save(s); File.WriteAllBytes(Path.Combine(root, "interrupted", s.Id.ToString("N") + ".psession.crash.tmp"), [1, 2, 3]); Equal(1, store.Load(s.Id).Entities.Count); });
        Test("Corrupt saved data returns a clear error without silently recovering", () => { var store = Store("corrupt"); var s = new Session(); store.Save(s); File.WriteAllBytes(Path.Combine(root, "corrupt", s.Id.ToString("N") + ".psession"), [0, 1, 2]); var ex = Throws<IOException>(() => store.Load(s.Id)); True(ex.Message.Contains("corrupt")); True(!store.List()[0].Readable); });
        Test("Tampered ciphertext is rejected by Windows DPAPI", () => { var store = Store("tampered"); var s = new Session(); s.Register("Ann", Category.PERSON); store.Save(s); string path = Path.Combine(root, "tampered", s.Id.ToString("N") + ".psession"); var bytes = File.ReadAllBytes(path); bytes[^10] ^= 0x7f; File.WriteAllBytes(path, bytes); Throws<IOException>(() => store.Load(s.Id)); });
        Test("Failed atomic replacement preserves the last valid dictionary", () => { var store = Store("locked-save"); var s = new Session(); s.Register("Ann", Category.PERSON); store.Save(s); s.Register("Beth", Category.PERSON); string path = Path.Combine(root, "locked-save", s.Id.ToString("N") + ".psession"); using (var held = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read)) { Throws<IOException>(() => store.Save(s)); } Equal(1, store.Load(s.Id).Entities.Count); True(s.Dirty); True(!Directory.GetFiles(Path.Combine(root, "locked-save")).Any(p => p.EndsWith(".tmp"))); });
        Test("Invalid encrypted mapping schema is rejected", () => { var store = Store("bad-schema"); var s = new Session(); var e = s.Register("Ann", Category.PERSON); var snapshot = new SessionSnapshot(1, s.Id, s.Name, 2, [new EntitySnapshot(e.Token, e.Category, e.Canonical, [new Alias("Ann", MatchMode.WholeValue), new Alias("Ann", MatchMode.WholeValue)], true)]); var bytes = Encoding.ASCII.GetBytes("PHANTOMSWITCH-DPAPI-1\n").Concat(new WindowsDataProtector().Protect(System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(snapshot))).ToArray(); Directory.CreateDirectory(Path.Combine(root, "bad-schema")); File.WriteAllBytes(Path.Combine(root, "bad-schema", s.Id.ToString("N") + ".psession"), bytes); Throws<IOException>(() => store.Load(s.Id)); });
        Test("Concurrent stale save rejected; newer dictionary preserved", () => { var store = Store("concurrent"); var s = new Session(); store.Save(s); var other = store.Load(s.Id); s.Register("Ann", Category.PERSON); store.Save(s); other.Register("Beth", Category.PERSON); Throws<IOException>(() => store.Save(other)); Equal("Ann", store.Load(s.Id).Entities[0].Canonical); });
        Test("Delete removes encrypted dictionary, backup and interrupted-write files", () => { var store = Store("delete"); var s = new Session(); store.Save(s); s.Register("Ann", Category.PERSON); store.Save(s); File.WriteAllBytes(Path.Combine(root, "delete", s.Id.ToString("N") + ".psession.crash.tmp"), [1]); store.Delete(s.Id); Equal(0, Directory.GetFiles(Path.Combine(root, "delete")).Length); });

        var app = new PhantomSwitch.App.App(); app.InitializeComponent(); app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
        Test("WPF main workflow, review, clipboard, sessions, saving, warnings and resize", DesktopWorkflow);
        Test("WPF temporary-only workflow performs no application file writes", TemporaryWorkflow);
        if (args.Contains("--clipboard")) Test("Real Windows clipboard explicit copy and editor paste", () =>
        {
            const string synthetic = "Phantom Switch synthetic clipboard verification";
            var clipboard = new SystemClipboardWriter();
            var dialogs = new FakeInteraction(); var w = new MainWindow(Store("clipboard"), dialogs, clipboard); w.Show(); Pump();
            clipboard.SetText(synthetic); Equal(synthetic, ReadClipboard());
            var original = (TextBox)w.FindName("Original"); original.Focus(); ApplicationCommands.Paste.Execute(null, original); Equal(synthetic, original.Text);
            ((TextBox)w.FindName("ValueInput")).Text = "synthetic"; ((Button)w.FindName("AddButton")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            ((Button)w.FindName("CopyProtectedButton")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Equal(((TextBox)w.FindName("ProtectedPreview")).Text, ReadClipboard());
            ((TabControl)w.FindName("Views")).SelectedIndex = 1; ((TextBox)w.FindName("Response")).Text = ReadClipboard();
            ((Button)w.FindName("PreviewRestoreButton")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); ((Button)w.FindName("CopyRestoredButton")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Equal(synthetic, ReadClipboard()); Equal(0, dialogs.Errors.Count); w.Close(); Pump();
        });
        if (args.Contains("--guide")) CreateGuideImages();
        app.Shutdown();
        Console.WriteLine($"RESULT: {passed} passed; {failed} failed."); return failed == 0 ? 0 : 1;
    }
    private static void DesktopWorkflow()
    {
        var dialogs = new FakeInteraction(); var clip = new RecordingClipboard(); var store = Store("desktop");
        var w = new MainWindow(store, dialogs, clip); w.Show(); Pump();
        try
        {
            T Get<T>(string name) where T : FrameworkElement => (T)w.FindName(name);
            void Click(string name) { var b = Get<Button>(name); True(b.IsEnabled, name + " enabled"); b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Pump(); }
            void Add(string value, Category c) { Get<TextBox>("ValueInput").Text = value; Get<ComboBox>("CategoryPicker").SelectedItem = c; Click("AddButton"); }
            var original = Get<TextBox>("Original");
            original.Text = "Draft an update to Sarah Chen at Northstar Manufacturing. The project budget is $25,000. Contact Sarah Chen at sarah@example.com.";
            original.Select(original.Text.IndexOf("Sarah Chen", StringComparison.Ordinal), 10); Click("SelectValueButton"); Equal("Sarah Chen", Get<TextBox>("ValueInput").Text); Click("AddButton");
            Click("ScanButton"); True(Get<ListBox>("Suggestions").Items.Count >= 2); Get<ListBox>("Suggestions").SelectedIndex = 0; True(original.SelectionLength > 0);
            Click("RejectButton"); Click("ScanButton"); Get<ListBox>("Suggestions").SelectedIndex = 0; Click("ApproveButton"); Click("ApproveAllButton");
            Equal(3, w.ActiveSession.Entities.Count); True(Get<TextBox>("ProtectedPreview").Text.Contains("$25,000"));
            var person = w.ActiveSession.Entities.Single(e => e.Category == Category.PERSON);
            Get<ListBox>("Mappings").SelectedItem = person; Get<TextBox>("ValueInput").Text = "S. Chen"; Click("AliasButton"); Equal(2, person.Aliases.Count);
            Click("CopyProtectedButton"); Equal(1, clip.Writes); True(person.Exported); string protectedText = clip.Text;
            True(!Get<Button>("CanonicalButton").IsEnabled);
            original.AppendText(" Sarah Chen"); Click("CopyProtectedButton"); True(clip.Text.EndsWith(person.Token));
            Get<TabControl>("Views").SelectedIndex = 1;
            Get<TextBox>("Response").Text = "Reply: " + protectedText + " [[PS_CHANGED_PERSON_999]]"; True(!Get<Button>("CopyRestoredButton").IsEnabled);
            Click("PreviewRestoreButton"); True(Get<TextBox>("RestoredPreview").Text.Contains("Sarah Chen")); True(Get<TextBlock>("RestorationState").Text.Contains("1 suspicious"));
            Click("CopyRestoredButton"); True(clip.Text.StartsWith("Reply: Draft an update to Sarah Chen"));
            Get<TextBox>("Response").AppendText(" edited"); True(!Get<Button>("CopyRestoredButton").IsEnabled);
            Click("SaveButton"); True(!w.ActiveSession.Dirty); Guid id = w.ActiveSession.Id;
            Get<TabControl>("Views").SelectedIndex = 0; Add("AB-123", Category.IDENTIFIER); True(Get<TextBlock>("SessionState").Text.Contains("unsaved"));
            dialogs.ConfirmAnswer = false; Click("CloseButton"); Equal(id, w.ActiveSession.Id); True(dialogs.ConfirmCalls > 0);
            Click("SaveButton"); Click("NewButton"); True(w.ActiveSession.Id != id); Equal("", original.Text); True(!Get<Button>("CopyRestoredButton").IsEnabled);
            Get<ComboBox>("SessionPicker").SelectedIndex = 0; Equal(id, w.ActiveSession.Id); True(original.Text.StartsWith("Draft"));
            dialogs.ConfirmAnswer = true; Click("CloseButton"); dialogs.Pick = (id, false); Click("ReopenButton"); Equal(id, w.ActiveSession.Id); Equal("", original.Text); Equal(person.Token, w.ActiveSession.Entities[0].Token);
            dialogs.Text = "Renamed synthetic session"; Click("RenameButton"); Equal(dialogs.Text, w.ActiveSession.Name); Click("SaveButton");
            Get<TextBox>("Response").Text = protectedText; Get<TabControl>("Views").SelectedIndex = 1; Click("PreviewRestoreButton"); True(Get<TextBox>("RestoredPreview").Text.Contains("Sarah Chen"));
            // Exercise standard WPF Copy command, including context-menu and keyboard command route.
            Get<TabControl>("Views").SelectedIndex = 0; original.Text = "Sarah Chen"; var preview = Get<TextBox>("ProtectedPreview"); preview.SelectAll(); ApplicationCommands.Copy.Execute(null, preview); Equal(person.Token, clip.Text);
            original.Text = person.Token; True(!Get<Button>("CopyProtectedButton").IsEnabled); True(!ApplicationCommands.Copy.CanExecute(null, preview));
            original.Text = "Sarah Chen"; original.Focus(); True(original.MoveFocus(new TraversalRequest(FocusNavigationDirection.Next))); True(Keyboard.FocusedElement != original);
            var peer = new TextBoxAutomationPeer(original); Equal("Original text", peer.GetName());
            True(w.InputBindings.Count >= 3);
            w.Width = 900; w.Height = 700; w.UpdateLayout(); Pump(); True(Get<Button>("CopyProtectedButton").ActualHeight > 0); Capture(w, "minimum-window.png");
            w.Width = 1280; w.Height = 920;
            original.Text = "Draft an update to Sarah Chen at Northstar Manufacturing. The project budget is $25,000.\r\nContact Sarah Chen at sarah@example.com.";
            w.UpdateLayout(); Pump(); Capture(w, "protect-window.png");
            Get<TabControl>("Views").SelectedIndex = 1; Get<TextBox>("Response").Text = "Update for " + person.Token + ": the budget remains $25,000.\n[[PS_CHANGED_PERSON_999]]"; Click("PreviewRestoreButton"); Capture(w, "restore-window.png");
            Click("DeleteButton"); True(!store.List().Any(s => s.Id == id));
            Equal(0, dialogs.Errors.Count);
        }
        finally { dialogs.ConfirmAnswer = true; w.Close(); Pump(); }
    }
    private static void TemporaryWorkflow()
    {
        string path = Path.Combine(root, "ui-never-created"); var dialogs = new FakeInteraction { ConfirmAnswer = false }; var clip = new RecordingClipboard(); var w = new MainWindow(new SessionStore(path, new BrokenProtector()), dialogs, clip); w.Show(); Pump();
        True(!((Button)w.FindName("SaveButton")).IsEnabled);
        ((TextBox)w.FindName("Original")).Text = "Temporary private example";
        ((TextBox)w.FindName("ValueInput")).Text = "private";
        ((Button)w.FindName("AddButton")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        w.Close(); True(w.IsVisible); dialogs.ConfirmAnswer = true; w.Close(); Pump(); True(!Directory.Exists(path));
    }
    private static void Capture(Window window, string name)
    {
        window.UpdateLayout(); var content = (FrameworkElement)window.Content;
        var image = new RenderTargetBitmap((int)Math.Ceiling(content.ActualWidth + content.Margin.Left + content.Margin.Right), (int)Math.Ceiling(content.ActualHeight + content.Margin.Top + content.Margin.Bottom), 96, 96, PixelFormats.Pbgra32);
        image.Render(window);
        var encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(image)); using var file = File.Create(Path.Combine(root, name)); encoder.Save(file);
    }
    private static void Pump() => Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
    private static string ReadClipboard()
    {
        // Another desktop process can briefly hold the clipboard between writes and assertions.
        for (int attempt = 0; ; attempt++)
        {
            try { return Clipboard.GetText(); }
            catch (System.Runtime.InteropServices.COMException) when (attempt < 9) { Thread.Sleep(100); }
        }
    }
    private static void CreateGuideImages()
    {
        var dialogs = new FakeInteraction(); var clipboard = new RecordingClipboard();
        var w = new MainWindow(Store("guide"), dialogs, clipboard); w.Width = 1280; w.Height = 1020; w.Show(); Pump();
        T Get<T>(string name) where T : FrameworkElement => (T)w.FindName(name);
        void Click(string name) { Get<Button>(name).RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Pump(); }
        dialogs.Text = "Project update"; Click("RenameButton");
        var original = Get<TextBox>("Original");
        original.Text = "Draft an update to Sarah Chen at Northstar Manufacturing.\r\n\r\nThe project budget is $25,000.\r\nContact Sarah Chen at sarah@example.com.";
        original.Select(original.Text.IndexOf("Sarah Chen", StringComparison.Ordinal), 10); Click("SelectValueButton");
        Capture(w, "01-select-a-detail.png"); Click("AddButton"); Click("ScanButton");
        Get<ListBox>("Suggestions").SelectedIndex = 0; Capture(w, "02-review-suggestions.png");
        Click("ApproveAllButton"); Click("CopyProtectedButton"); Capture(w, "03-copy-protected-text.png");
        var person = w.ActiveSession.Entities.Single(e => e.Category == Category.PERSON);
        var org = w.ActiveSession.Entities.Single(e => e.Category == Category.ORGANIZATION);
        var email = w.ActiveSession.Entities.Single(e => e.Category == Category.EMAIL);
        Get<TabControl>("Views").SelectedIndex = 1;
        Get<TextBox>("Response").Text = $"Subject: Project update\r\n\r\nHi {person.Token},\r\n\r\nHere is the update for {org.Token}. The project budget remains $25,000.\r\nPlease send questions to {email.Token}.";
        Click("PreviewRestoreButton"); Capture(w, "04-restore-the-response.png");
        Get<TextBox>("Response").AppendText("\r\n\r\nUnrecognized reference: [[PS_CHANGED_PERSON_999]]");
        Click("PreviewRestoreButton"); Capture(w, "05-review-changed-tokens.png");
        w.Close(); Pump();
    }
    private static SessionStore Store(string name) => new(Path.Combine(root, name));
    private static void Test(string name, Action action) { try { action(); passed++; Console.WriteLine("PASS " + name); } catch (Exception ex) { failed++; Console.WriteLine("FAIL " + name + " :: " + ex.GetType().Name + " " + ex.Message + "\n" + ex.StackTrace); } }
    private static void True(bool condition, string message = "Expected true") { if (!condition) throw new Exception(message); }
    private static void Equal<T>(T expected, T actual) { if (!EqualityComparer<T>.Default.Equals(expected, actual)) throw new Exception($"Expected {expected}; got {actual}"); }
    private static T Throws<T>(Action action) where T : Exception { try { action(); } catch (T ex) { return ex; } throw new Exception("Expected " + typeof(T).Name); }
    private sealed class BrokenProtector : IDataProtector { public byte[] Protect(byte[] p) => throw new CryptographicException(); public byte[] Unprotect(byte[] p) => throw new CryptographicException(); }
    private sealed class ToggleProtector : IDataProtector { private readonly WindowsDataProtector inner = new(); public bool Fail; public byte[] Protect(byte[] p) => Fail ? throw new CryptographicException() : inner.Protect(p); public byte[] Unprotect(byte[] p) => inner.Unprotect(p); }
    private sealed class RecordingClipboard : IClipboardWriter { public string Text = ""; public int Writes; public void SetText(string value) { Text = value; Writes++; } }
    private sealed class FakeInteraction : IUserInteraction
    {
        public bool ConfirmAnswer = true; public int ConfirmCalls; public string? Text; public (Guid, bool)? Pick; public List<string> Errors = [];
        public string? AskText(Window owner, string title, string initial) => Text;
        public bool Confirm(Window owner, string text) { ConfirmCalls++; return ConfirmAnswer; }
        public void Inform(Window owner, string text) => Errors.Add(text);
        public (Guid Id, bool Backup)? PickSaved(Window owner, IReadOnlyList<SavedEntry> entries, bool deleting = false) => Pick;
    }
}
