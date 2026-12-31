using Roxyz0501.Dalamud.CommonUi;

namespace RetainerRecall;

internal static class PluginDependencies
{
    public static readonly PluginDependency[] Items =
    [
        new("Marketbuddy", "Marketbuddy", false,
            new("Sets prices during AutoRetainer runs and supplies the optional stack limit for batch listing.",
                "AutoRetainer巡回時の価格設定と、連続出品時の数量制限に使用します。",
                "Bestimmt die Preise bei AutoRetainer-Durchläufen und optional die Stapelgröße bei Serienangeboten.",
                "Détermine les prix pendant les tournées AutoRetainer et peut limiter la quantité par lot.",
                "AutoRetainer 순회 중 가격을 결정하며 연속 출품 시 수량 제한에도 사용할 수 있습니다.",
                "为 AutoRetainer 轮转上架定价，也可提供连续上架时的数量限制。",
                "為 AutoRetainer 巡迴上架定價，也可提供連續上架時的數量限制。"),
            new("Required for automatic listing during AutoRetainer runs. Manual batch listing and retrieval are available independently.",
                "巡回中の自動出品に必要です。手動の連続出品・回収は単体で利用できます。",
                "Für automatische Angebote bei Durchläufen erforderlich. Manuelle Serienangebote und Rücknahmen funktionieren eigenständig.",
                "Nécessaire à la mise en vente pendant les tournées. La mise en vente par lots et le retrait manuels restent disponibles.",
                "순회 중 자동 출품에 필요합니다. 수동 연속 출품과 회수는 단독으로 사용할 수 있습니다.",
                "轮转时自动上架需要此插件。手动连续上架和取回可独立使用。",
                "巡迴時自動上架需要此外掛程式。手動連續上架和取回可獨立使用。"),
            "https://github.com/PunishXIV/Marketbuddy#installation"),
        new("AutoRetainer", "AutoRetainer", false,
            new("Opens a listing opportunity while visiting each retainer, including in multi-mode.",
                "マルチモードを含む巡回で、リテイナーを呼び出した際に自動出品を行います。",
                "Ermöglicht automatische Angebote beim Besuch eines Gehilfen, auch im Multimodus.",
                "Permet la mise en vente à chaque visite d’un servant, y compris en mode multi.",
                "멀티 모드를 포함해 집사를 호출할 때 자동으로 출품할 수 있습니다.",
                "可在轮转访问雇员时自动上架，也支持多角色模式。",
                "可在巡迴拜訪雇員時自動上架，也支援多角色模式。"))
    ];

    // Include the exact common source's UI text without modifying the shared implementation.
    public static string FontText
    {
        get
        {
            using var reader = new StreamReader(typeof(PluginDependencies).Assembly.GetManifestResourceStream("RetainerRecall.StandardPluginInfo.source")!);
            return reader.ReadToEnd() + string.Concat(Items.SelectMany(d => L.Codes.Select(c => d.Purpose.Get(c) + d.Note?.Get(c))));
        }
    }
}
