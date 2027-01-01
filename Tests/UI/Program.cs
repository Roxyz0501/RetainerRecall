using System.Reflection;
using System.Runtime.InteropServices;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.Command;
using Dalamud.Interface.ManagedFontAtlas;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using RetainerRecall;

unsafe class Program
{
    static T Stub<T>() where T : class => DispatchProxy.Create<T, Dummy>();
    static void Check(bool value, string label) { if (!value) throw new Exception(label); Console.WriteLine("PASS " + label); }
    static void Main(string[] args)
    {
        if (args is ["--frames"]) { FrameChecks.Run(); return; }
        string Source(string name) { using var r = new StreamReader(typeof(Program).Assembly.GetManifestResourceStream("Contract." + name)!); return r.ReadToEnd(); }
        var pluginSource = Source("Plugin.cs");
        var helperSource = Source("StandardPluginTabs.cs");
        var trailingCall = pluginSource.IndexOf("StandardPluginTabs.DrawStandardTrailingTabs(", StringComparison.Ordinal);
        Check(trailingCall > pluginSource.LastIndexOf("ImGui.BeginTabItem(", StringComparison.Ordinal) && trailingCall == pluginSource.LastIndexOf("StandardPluginTabs.DrawStandardTrailingTabs(", StringComparison.Ordinal), "one trailing helper follows every plugin-specific tab");
        var settingsAt = helperSource.IndexOf("{settingsLabel}###{settingsStableId}", StringComparison.Ordinal);
        var commandsAt = helperSource.IndexOf("{commandsLabel}###PluginCommandReference", StringComparison.Ordinal);
        var languageAt = helperSource.IndexOf("{languageSettingsLabel}###LanguageSettings", StringComparison.Ordinal);
        var infoAt = helperSource.IndexOf("{infoLabel}###DependencyInfo", StringComparison.Ordinal);
        var supportAt = helperSource.IndexOf("{supportLabel}###Support", StringComparison.Ordinal);
        Check(settingsAt >= 0 && settingsAt < commandsAt && commandsAt < infoAt && infoAt < languageAt && languageAt < supportAt, "shared tabs ordered Settings, Commands, Information, Language settings, Support");
        Check(pluginSource.Contains("PluginDependencies.Items.Length == 0 ? null") && helperSource.Contains("drawInfo != null &&"), "zero definitions hide Information, independently of installation state");
        var output = Path.GetFullPath(args.Length > 0 ? args[0] : "artifacts"); Directory.CreateDirectory(output);
        using var game = args.Length > 1 ? new Lumina.GameData(args[1]) : null;
        var realData = game == null ? null : new TestGameData(game);
        Dummy.ConfigPath = Path.Combine(Path.GetTempPath(), "RetainerRecall-ui-" + Guid.NewGuid().ToString("N"), "config.json");
        Directory.CreateDirectory(Path.GetDirectoryName(Dummy.ConfigPath)!);
        File.WriteAllText(Dummy.ConfigPath, ConfigurationFile.Encode(Dummy.Config));
        ImGui.CreateContext(); var io = ImGui.GetIO(); io.DisplaySize = new(1440, 900); io.DeltaTime = 1f / 60; io.ConfigInputTrickleEventQueue = false;
        io.IniFilename = null;
        CommandChecks.UsePrivateClipboard(io);
        using (var plugin = new Plugin(Stub<IDalamudPluginInterface>(), Stub<ICommandManager>(), Stub<IFramework>(), Stub<IAddonLifecycle>(), Stub<IGameGui>(), Stub<IPlayerState>(), Stub<IPluginLog>(), Stub<IKeyState>(), Stub<IClientState>(), Stub<IChatGui>(), Stub<ICondition>(), realData ?? Stub<IDataManager>(), Stub<IGameInteropProvider>(), Stub<IMarketBoard>(), Stub<IContextMenu>()))
        {
            var persistence = (ConfigurationPersistence)typeof(Plugin).GetField("persistence", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(plugin)!;
            Dummy.Config = persistence.Config;
            var storage = (ConfigurationFile)typeof(ConfigurationPersistence).GetField("file", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(persistence)!;
            io.Fonts.Build();
            var common = typeof(Plugin).Assembly.GetType("Roxyz0501.Dalamud.CommonUi.StandardPluginTabs")!;
            var languages = (IReadOnlyList<(string Code, string SelfName)>)common.GetProperty("Languages")!.GetValue(null)!;
            Check(languages.Select(x => x.Code).SequenceEqual(L.Codes) && languages.Select(x => x.SelfName).SequenceEqual(L.Names), "canonical language order and self-names match stored codes");
            Check(Dummy.Fonts.Count == 4, "production font callback loaded all four CJK faces");
            var dependencyType = typeof(Plugin).Assembly.GetType("RetainerRecall.PluginDependencies")!;
            var commandChecks = new CommandChecks(plugin);
            var required = string.Concat(L.AllStrings) + (string)dependencyType.GetProperty("FontText")!.GetValue(null)! + commandChecks.FontText + "言語 / Language";
            foreach (var font in Dummy.Fonts)
            {
                foreach (var ch in required.Distinct().Where(c => !char.IsControl(c) && c != '\u200B'))
                    if (font.FindGlyphNoFallback(ch) == null) throw new Exception($"Missing glyph U+{(int)ch:X4}");
            }
            Check(true, "every translated glyph and language name covered in all font faces");
            var textures = new Dictionary<ulong, (nint, int, int)>();
            for (var i = 0; i < io.Fonts.Textures.Size; i++)
            {
                byte* pixels; int w = 0, h = 0, bpp = 0; io.Fonts.GetTexDataAsRGBA32(i, &pixels, &w, &h, &bpp); io.Fonts.SetTexID(i, new ImTextureID((ulong)i + 1)); textures[(ulong)i + 1] = ((nint)pixels, w, h);
            }
            var draw = typeof(Plugin).GetMethod("Draw", BindingFlags.Instance | BindingFlags.NonPublic)!;
            var setLanguage = typeof(Plugin).GetMethod("SetLanguage", BindingFlags.Instance | BindingFlags.NonPublic)!;
            void Frame() { ImGui.NewFrame(); draw.Invoke(plugin, null); ImGui.Render(); }
            void Click(float x, float y) { io.AddMousePosEvent(x, y); Frame(); io.AddMouseButtonEvent(0, true); Frame(); io.AddMouseButtonEvent(0, false); Frame(); Frame(); }
            void Tab(string key)
            {
                var center = CommandChecks.TabCenter(key);
                Click(center.X, center.Y);
            }
            commandChecks.VerifyHandlers(Check);
            Dummy.Commands["/retainerlisting"].Handler("/retainerlisting", "");
            foreach (var code in L.Codes)
            {
                setLanguage.Invoke(plugin, [code]);
                for (var i = 0; i < 3; i++) Frame();
                Check(Dummy.Config.Language == code && Dummy.Commands["/retainerlisting"].HelpMessage == L.T("CommandHelp"), code + " switches settings and command help immediately");
                persistence.Flush();
                var persisted = ConfigurationFile.Decode(File.ReadAllText(Dummy.ConfigPath));
                Check(persisted.Language == code && !persisted.InitializeLanguage(() => "ja", () => "en"), code + " saved choice survives restart");
                Renderer.Render(ImGui.GetDrawData(), textures, Path.Combine(output, code + "-listing.bmp"));
            }
            setLanguage.Invoke(plugin, ["en"]); Frame(); Frame();
            // Coordinates use the default window at (60,60); language selection has its own tab.
            Tab("PatrolTab");
            var patrolEnabled = Dummy.Config.EnablePatrolListing;
            Click(79, 130);
            Check(Dummy.Config.EnablePatrolListing != patrolEnabled, "AutoRetainer setting changes through mouse input");
            Click(79, 130);
            if (realData != null)
            {
                var item = realData.GetExcelSheet<Lumina.Excel.Sheets.Item>().First(x => x.RowId > 100 && !x.IsUntradable && x.ItemSearchCategory.RowId != 0);
                Click(125, 273);
                io.AddKeyEvent(ImGuiKey.ModCtrl, true); io.AddKeyEvent(ImGuiKey.A, true); Frame();
                io.AddKeyEvent(ImGuiKey.A, false); io.AddKeyEvent(ImGuiKey.ModCtrl, false); Frame();
                foreach (var digit in item.RowId.ToString()) io.AddInputCharacter(digit);
                Frame();
                Click(108, 321);
                Check(Dummy.Config.PatrolItemIds.SequenceEqual([item.RowId]), "valid marketable item registered by entering its real game ID");
                Click(108, 321);
                Check(Dummy.Config.PatrolItemIds.Count == 1, "duplicate registration prevented");
                var target = new PatrolList { Name = "Materials" };
                Dummy.Config.PatrolLists.Add(target);
                var choices = (Dalamud.Game.Gui.ContextMenu.MenuItem[])typeof(Plugin).GetMethod("ListChoices", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(plugin, [item.RowId, "Test"])!;
                Check(choices.Length == 2 && !choices[0].IsEnabled && choices[1].IsEnabled, "submenu disables only lists already containing this item");
                choices[1].OnClicked!(null!);
                choices[1].OnClicked!(null!);
                Check(target.Items.SequenceEqual([item.RowId]) && !target.Enabled, "menu registers once in the chosen list without enabling it");
                Dummy.Config.PatrolLists.Remove(target);
                int sheetReads = realData.SheetReads;
                for (var j = 0; j < 30; j++) Frame();
                Check(realData.SheetReads == sheetReads, "passive patrol rendering uses cached display names");
                var visit = typeof(Plugin).GetField("patrol", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(plugin)!;
                var phase = visit.GetType().GetField("phase", BindingFlags.Instance | BindingFlags.NonPublic)!;
                phase.SetValue(visit, Enum.Parse(phase.FieldType, "Requested"));
                Frame(); Click(90, 397);
                Check(Dummy.Config.PatrolItemIds.SequenceEqual([item.RowId]), "active visit preserves item registration when remove is clicked");
                phase.SetValue(visit, Enum.Parse(phase.FieldType, "Idle"));
                Frame(); Click(90, 370);
                Check(Dummy.Config.PatrolItemIds.Count == 0, "remove is available when the visit ends");
            }
            void EditList(string name, float button)
            {
                Click(600, 203);
                var popup = ImGui.GetCurrentContext().OpenPopupStack;
                if (popup.Size == 0) throw new Exception("Missing list editor");
                var pos = popup.Data[0].Window->Pos;
                typeof(Plugin).GetField("listName", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(plugin, name);
                Frame(); Frame();
                Click(pos.X + button, pos.Y + 66);
            }
            EditList("Materials", 20);
            Check(Dummy.Config.PatrolLists.Count == 2 && Dummy.Config.PatrolLists[1] is { Name: "Materials", Enabled: false }, "create an inactive list");
            Click(420, 203);
            Check(Dummy.Config.PatrolLists[1].Enabled, "toggle the selected list");
            EditList("Supplies", 84);
            Check(Dummy.Config.PatrolLists[1].Name == "Supplies", "rename the selected list");
            EditList("Supplies", 150);
            Check(Dummy.Config.PatrolLists.Count == 2, "delete requires confirmation");
            var confirm = ImGui.GetCurrentContext().OpenPopupStack;
            if (confirm.Size == 0) throw new Exception("Missing confirmation");
            var confirmAt = confirm.Data[0].Window->Pos;
            Click(confirmAt.X + 20, confirmAt.Y + 37);
            Check(Dummy.Config.PatrolLists.Count == 1, "delete selected list after confirmation");
            Tab("SettingsTab");
            Renderer.Render(ImGui.GetDrawData(), textures, Path.Combine(output, "en-settings.bmp"));
            var enabled = Dummy.Config.EnableListing;
            Click(79, 148);
            Check(Dummy.Config.EnableListing != enabled, "checkbox remains usable after seven language switches");
            Click(79, 148);
            Tab("LanguageSettings");
            Click(180, 136);
            Renderer.Render(ImGui.GetDrawData(), textures, Path.Combine(output, "language-menu.bmp"));
            Click(120, 165);
            Check(Dummy.Config.Language == "ja", "language dropdown applies selection immediately through mouse input");
            var saves = storage.Saves;
            for (int i = 0; i < 10; i++) Frame();
            setLanguage.Invoke(plugin, ["ja"]);
            Check(storage.Saves == saves, "rendering and reselecting current language do not write configuration");
            Tab("RecallTab"); Tab("SettingsTab"); Tab("SupportTab"); Tab("LanguageSettings");
            Check(storage.Saves == saves, "tab navigation performs zero configuration writes");
            Renderer.Render(ImGui.GetDrawData(), textures, Path.Combine(output, "en-interaction.bmp"));
            foreach (var code in new[] { "de", "fr", "ko", "zh-Hans", "zh-Hant", "ja", "en" })
            {
                setLanguage.Invoke(plugin, [code]); Frame(); Frame();
                Tab("PatrolTab");
                Renderer.Render(ImGui.GetDrawData(), textures, Path.Combine(output, code + "-patrol.bmp"));
                Tab("SettingsTab");
                Renderer.Render(ImGui.GetDrawData(), textures, Path.Combine(output, code + "-settings.bmp"));
                Tab("Commands");
                Renderer.Render(ImGui.GetDrawData(), textures, Path.Combine(output, code + "-commands.bmp"));
                commandChecks.Verify(code, draw, Click, Check);
                Tab("LanguageSettings");
                Renderer.Render(ImGui.GetDrawData(), textures, Path.Combine(output, code + "-language.bmp"));
                Tab("RecallTab");
                Renderer.Render(ImGui.GetDrawData(), textures, Path.Combine(output, code + "-recall.bmp"));
                Tab("SupportTab");
                Renderer.Render(ImGui.GetDrawData(), textures, Path.Combine(output, code + "-support.bmp"));
            }
            commandChecks.VerifyTranslations(Check);
            setLanguage.Invoke(plugin, ["en"]); Frame(); Frame();
            var reads = Dummy.InstalledReads;
            Tab("Information");
            Check(Dummy.InstalledReads == reads + 1, "Information reads local plugin status on first open");
            var info = typeof(Plugin).GetField("info", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(plugin)!;
            var cache = info.GetType().GetField("installed", BindingFlags.Instance | BindingFlags.NonPublic)!;
            Check(((Dictionary<string, bool>)cache.GetValue(info)!).Count == 0, "no installed plugins retains visible optional Marketbuddy definition");
            for (int i = 0; i < 20; i++) Frame();
            Tab("SettingsTab"); Tab("Information");
            Check(Dummy.InstalledReads == reads + 1 && Dummy.InstallerOpens == 0, "rendering/reopening does not reread status or open installer");
            Renderer.Render(ImGui.GetDrawData(), textures, Path.Combine(output, "en-info.bmp"));
            Click(750, 249);
            Check(Dummy.InstallerOpens == 1 && Dummy.LastInstallerSearch == "Marketbuddy" && Dummy.LastInstallerKind == "AllPlugins", "explicit Install click opens installer filtered to Marketbuddy");
            Dummy.DependencyState = false;
            Click(100, 135);
            Check(((Dictionary<string, bool>)cache.GetValue(info)!)["Marketbuddy"] == false, "refresh distinguishes installed but disabled");
            Click(750, 249);
            Check(Dummy.InstallerOpens == 2 && Dummy.LastInstallerKind == "InstalledPlugins", "explicit Manage click opens installed plugin management");
            Dummy.DependencyState = true; Click(100, 135);
            Check(((Dictionary<string, bool>)cache.GetValue(info)!)["Marketbuddy"], "refresh distinguishes loaded dependency");
            Dummy.FailStatus = true; Click(100, 135);
            Check(cache.GetValue(info) == null, "status failure remains unknown rather than uninstalled");
            Dummy.FailStatus = false; Dummy.DependencyState = null; Click(100, 135);
            foreach (var code in L.Codes)
            {
                setLanguage.Invoke(plugin, [code]); Frame(); Frame();
                Renderer.Render(ImGui.GetDrawData(), textures, Path.Combine(output, code + "-info.bmp"));
            }
            Dummy.Commands["/retainerrecall"].Handler("/retainerrecall", ""); Frame();
            Check(ImGui.GetDrawData().TotalVtxCount > 0, "legacy command opens settings");
            setLanguage.Invoke(plugin, ["de"]);
            Dummy.Events["Logout"]!.DynamicInvoke(0, 0);
            Check(storage.Load().Config.Language == "de", "real logout event flushes pending UI configuration");
            setLanguage.Invoke(plugin, ["fr"]);
        }
        Check(Dummy.Commands.Count == 0, "command handlers disposed");
        Check(Dummy.Events.Values.All(x => x == null), "framework, UI and logout callbacks detached");
        Check(ConfigurationFile.Decode(File.ReadAllText(Dummy.ConfigPath)).Language == "fr", "plugin Dispose flushes pending configuration");
        Check(Dummy.SaveCount == 0, "no legacy per-event SavePluginConfig writes");
        Directory.Delete(Path.GetDirectoryName(Dummy.ConfigPath)!, true);
        ImGui.DestroyContext();
        foreach (var pin in Dummy.Pins) pin.Free();
    }
}

public unsafe class Dummy : DispatchProxy
{
    public static Configuration Config = new() { Language = "en" };
    public static string ConfigPath = "";
    public static Dictionary<string, Delegate?> Events = [];
    public static string Saved = "";
    public static int SaveCount, ProcessedCommands;
    public static int InstalledReads, InstallerOpens;
    public static bool? DependencyState;
    public static bool FailStatus;
    public static string? LastInstallerSearch, LastInstallerKind;
    public static Dictionary<string, CommandInfo> Commands = [];
    public static List<ImFontPtr> Fonts = [];
    public static List<GCHandle> Pins = [];
    public ImFontPtr Font;
    protected override object? Invoke(MethodInfo? method, object?[]? args)
    {
        if (method!.Name.StartsWith("add_")) { var key = method.Name[4..]; Events.TryGetValue(key, out var old); Events[key] = Delegate.Combine(old, (Delegate)args![0]!); return null; }
        if (method.Name.StartsWith("remove_")) { var key = method.Name[7..]; Events.TryGetValue(key, out var old); Events[key] = Delegate.Remove(old, (Delegate)args![0]!); return null; }
        switch (method!.Name)
        {
            case "GetIpcSubscriber": return DispatchProxy.Create(method.ReturnType, typeof(Dummy));
            case "get_InstalledPlugins":
                InstalledReads++;
                if (FailStatus) throw new IOException("synthetic status failure");
                var itemType = method.ReturnType.GetGenericArguments()[0];
                var items = Array.CreateInstance(itemType, DependencyState.HasValue ? 1 : 0);
                if (DependencyState.HasValue) items.SetValue(DispatchProxy.Create(itemType, typeof(Dummy)), 0);
                return items;
            case "get_InternalName": return "Marketbuddy";
            case "get_IsLoaded": return DependencyState == true;
            case "OpenPluginInstallerTo": InstallerOpens++; LastInstallerKind = args![0]!.ToString(); LastInstallerSearch = (string)args[1]!; return true;
            case "get_ConfigFile": return new FileInfo(ConfigPath);
            case "GetPluginConfig": return Config;
            case "SavePluginConfig": SaveCount++; Saved = Newtonsoft.Json.JsonConvert.SerializeObject(args![0]); return null;
            case "AddHandler": return Commands.TryAdd((string)args![0]!, (CommandInfo)args[1]!);
            case "ProcessCommand": ProcessedCommands++; return true;
            case "RemoveHandler": return Commands.Remove((string)args![0]!);
            case "get_UiBuilder": case "get_FontAtlas": return DispatchProxy.Create(method.ReturnType, typeof(Dummy));
            case "get_BuildStep": return FontAtlasBuildStep.PreBuild;
            case "NewDelegateFontHandle":
                var toolkit = DispatchProxy.Create<IFontAtlasBuildToolkitPreBuild, Dummy>();
                ((FontAtlasBuildStepDelegate)args![0]!)(toolkit);
                var handle = DispatchProxy.Create<IFontHandle, Dummy>(); ((Dummy)(object)handle).Font = Fonts.Last(); return handle;
            case "AddDalamudAssetFont":
                var safe = (SafeFontConfig)args![1]!;
                var pin = GCHandle.Alloc(safe.GlyphRanges, GCHandleType.Pinned); Pins.Add(pin);
                var native = ImGui.ImFontConfig();
                native.FontDataOwnedByAtlas = true; native.OversampleH = 2; native.OversampleV = 1; native.RasterizerMultiply = 1; native.GlyphMaxAdvanceX = float.MaxValue; native.FontNo = safe.FontNo;
                var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "XIVLauncher/dalamudAssets/dev/UIRes/NotoSansCJK-Regular.ttc");
                var font = ImGui.GetIO().Fonts.AddFontFromFileTTF(path, safe.SizePx, native, (ushort*)pin.AddrOfPinnedObject());
                native.Destroy(); Fonts.Add(font); return font;
            case "Push": ImGui.PushFont(Font); return new PopFont();
        }
        return method.ReturnType == typeof(void) ? null : method.ReturnType.IsValueType ? Activator.CreateInstance(method.ReturnType) : null;
    }
    private sealed class PopFont : IDisposable { public void Dispose() => ImGui.PopFont(); }
}
