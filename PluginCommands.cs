using Roxyz0501.Dalamud.CommonUi;

namespace RetainerRecall;

internal static class PluginCommands
{
    public static readonly string[] Roots = ["/retainerlisting", "/retainerrecall"];
    public const string Stop = "stop";

    public static StandardPluginCommands CreateTab()
    {
        var open = new InfoText(
            "Open the settings window.", "設定画面を開きます。",
            "Öffnet die Einstellungen.", "Ouvre la fenêtre des paramètres.",
            "설정 창을 엽니다.", "打开设置窗口。", "開啟設定視窗。");
        var stop = new InfoText(
            "Stop the current listing or retrieval.", "実行中の出品・回収を停止します。",
            "Stoppt das laufende Einstellen oder Zurücknehmen von Angeboten.",
            "Arrête la mise en vente ou le retrait en cours.",
            "진행 중인 출품 또는 회수를 중지합니다.", "停止当前的上架或取回操作。", "停止目前的上架或取回操作。");

        return new(Roots.SelectMany(root => new PluginCommand[]
        {
            new(root, open),
            new(root, stop, [Stop]),
        }).ToArray());
    }
}
