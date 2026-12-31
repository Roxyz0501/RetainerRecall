using System.Numerics;
using System.Reflection;
using System.Runtime.InteropServices;
using Dalamud.Bindings.ImGui;
using RetainerRecall;

internal sealed unsafe class CommandChecks
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private static readonly string[] TabKeys = ["ListingTab", "RecallTab", "PatrolTab", "SettingsTab", "Commands", "Information", "LanguageSettings", "SupportTab"];
    private static readonly string[] Inputs = ["/retainerlisting", "/retainerlisting stop", "/retainerrecall", "/retainerrecall stop"];
    private static readonly List<string> Clipboard = [];
    private readonly Plugin plugin;
    private readonly object[] descriptions;
    private readonly HashSet<string> translations = [];
    public string FontText { get; }

    public CommandChecks(Plugin plugin)
    {
        this.plugin = plugin;
        var tab = typeof(Plugin).GetField("commandsTab", Private)!.GetValue(plugin)!;
        var type = tab.GetType();
        FontText = string.Concat(L.Codes.Select(code => (string)type.GetMethod("GetFontText")!.Invoke(tab, [code])!));
        var rows = (object[])type.GetFields(Private).Single(f => f.FieldType.GetElementType()?.Name == "PluginCommand").GetValue(tab)!;
        descriptions = rows.Select(r => r.GetType().GetProperty("Description")!.GetValue(r)!).ToArray();
    }

    // Override both clipboard hooks on the private context before any ImGui frame.
    public static void UsePrivateClipboard(ImGuiIOPtr io)
    {
        io.GetClipboardTextFn = null;
        io.SetClipboardTextFn = (delegate* unmanaged[Cdecl]<void*, byte*, void>)&Capture;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvCdecl)])]
    private static void Capture(void* _, byte* text) => Clipboard.Add(Marshal.PtrToStringUTF8((nint)text) ?? "");

    public void VerifyHandlers(Action<bool, string> check)
    {
        var settings = typeof(Plugin).GetField("settings", Private)!;
        var stop = typeof(Plugin).GetField("stopRequested", Private)!;
        foreach (var root in Inputs.Where(input => !input.Contains(' ')))
        {
            foreach (var (argument, stops) in new[] { ("", false), ("stop", true), ("  StOp  ", true), ("stop now", false) })
            {
                Dummy.Commands[root].Handler(root, argument);
                check((bool)settings.GetValue(plugin)! == !stops && (bool)stop.GetValue(plugin)! == stops,
                    $"{root} with '{argument}' selects " + (stops ? "stop" : "settings"));
                settings.SetValue(plugin, false);
                stop.SetValue(plugin, false);
            }
        }
    }

    // ImGui may shrink translated labels. Click the actual laid-out tab instead of
    // estimating positions from the uncompressed text widths.
    public static Vector2 TabCenter(string key)
    {
        var bar = ImGui.GetCurrentContext().TabBars.Buf[0];
        if (bar.Tabs.Size != TabKeys.Length) throw new Exception("Unexpected tab count " + bar.Tabs.Size);
        var tab = bar.Tabs[Array.IndexOf(TabKeys, key)];
        return new(bar.BarRect.Min.X + tab.Offset + tab.Width / 2 - bar.ScrollingAnim,
            (bar.BarRect.Min.Y + bar.BarRect.Max.Y) / 2);
    }

    public void Verify(string code, MethodInfo draw, Action<float, float> click, Action<bool, string> check)
    {
        var (title, subcommand) = code switch
        {
            "ja" => ("コマンド", "サブコマンド"),
            "de" => ("Befehle", "Unterbefehl"),
            "fr" => ("Commandes", "Sous-commande"),
            "ko" => ("명령어", "하위 명령어"),
            "zh-Hans" => ("命令", "子命令"),
            "zh-Hant" => ("指令", "子指令"),
            "en" => ("Commands", "Subcommand"),
            _ => throw new ArgumentException(code)
        };
        var bar = ImGui.GetCurrentContext().TabBars.Buf[0];
        string Name(int i) => Marshal.PtrToStringUTF8((nint)(bar.TabsNames.Buf.Data + bar.Tabs[i].NameOffset))!;
        check(bar.VisibleTabId == bar.Tabs[4].ID && Name(3).EndsWith("###Settings") &&
            Name(4) == title + "###PluginCommandReference" && Name(5).EndsWith("###DependencyInfo") &&
            Name(6).EndsWith("###LanguageSettings") && Name(7).EndsWith("###Support"),
            code + " opens localized Commands immediately after Settings and before Information");

        // Capture ImGui's own rendered text before testing the separate copy buttons.
        Clipboard.Clear();
        ImGui.NewFrame();
        ImGui.LogToClipboard();
        draw.Invoke(plugin, null);
        ImGui.LogFinish();
        ImGui.Render();
        var text = string.Join("", Clipboard);
        var localized = descriptions.Select(d => (string)d.GetType().GetMethod("Get")!.Invoke(d, [code])!).ToArray();
        check(localized.Length == Inputs.Length && localized[0] != localized[1] &&
            localized.All(s => !string.IsNullOrWhiteSpace(s) && text.Contains(s, StringComparison.Ordinal)),
            code + " renders descriptions for each command");
        translations.Add(string.Join("\n", localized));
        var context = ImGui.GetCurrentContext();
        var tables = context.Tables.Buf;
        var table = Enumerable.Range(0, tables.Size).Select(i => tables[i]).Single(t => t.LastFrameActive == context.FrameCount);
        check(table.ColumnsCount == 4 && text.Contains(subcommand + " 1"), code + " shows exactly one localized subcommand column");

        var buttons = CopyButtons(table.Columns.Data[3].WorkMinX);
        check(buttons.Count == Inputs.Length && Dummy.Commands.Keys.Order().SequenceEqual(Inputs.Where(c => !c.Contains(' ')).Order()),
            code + " four copy buttons cover the two registered commands and stop");
        Clipboard.Clear();
        for (int i = 0; i < buttons.Count; i++)
        {
            click(buttons[i].X, buttons[i].Y);
            check(Clipboard.Count == i + 1 && Clipboard[i] == Inputs[i], code + " click copies " + Inputs[i]);
        }
        check(Dummy.ProcessedCommands == 0 && !(bool)typeof(Plugin).GetField("stopRequested", Private)!.GetValue(plugin)!,
            code + " copying never dispatches a command or requests a stop");
    }

    // Locate the filled button rectangles in the copy column. Wrapped translations
    // change the row heights between languages.
    private static List<Vector2> CopyButtons(float left)
    {
        var result = new List<Vector2>();
        var dd = ImGui.GetDrawData();
        var color = ImGui.GetColorU32(ImGuiCol.Button);
        for (var i = 0; i < dd.CmdListsCount; i++)
        {
            var vertices = new ImDrawListPtr(dd.CmdLists[i]).VtxBuffer;
            for (var j = 0; j + 3 < vertices.Size; j++)
            {
                var a = vertices[j];
                if (a.Col != color || MathF.Abs(a.Pos.X - left) > 1) continue;
                var c = vertices[j + 2];
                if (c.Col == color && c.Pos.X > a.Pos.X && c.Pos.Y > a.Pos.Y)
                    result.Add((a.Pos + c.Pos) / 2);
            }
        }
        return result;
    }

    public void VerifyTranslations(Action<bool, string> check) =>
        check(translations.Count == 7, "all seven languages have distinct command descriptions");
}
