using Dalamud.Bindings.ImGui;
using FFXIVClientStructs.FFXIV.Client.Game;
using Lumina.Excel.Sheets;

namespace RetainerRecall;

public sealed unsafe partial class Plugin
{
    private const int PatrolRowsPerPage = 12;
    private readonly Dictionary<uint, string> registeredPatrolNames = [];
    private (uint Id, string Name)[] patrolBagItems = [];
    private bool patrolBagsLoaded;
    private int patrolInputId;
    private string? patrolInputName;
    private int patrolPage;

    private void DrawPatrolSettingsTab()
    {
        if (!ImGui.BeginTabItem(L.Label("PatrolTab"))) return;
        if (Check("PatrolEnable", ref config.EnablePatrolListing)) persistence.Changed();
        ImGui.TextWrapped(L.T("PatrolHelp"));
        DrawPatrolStatus();
        ImGui.Separator();

        ImGui.BeginDisabled(patrol.Active);
        ImGui.SetNextItemWidth(-1);
        if (ImGui.BeginCombo("###PatrolBagItems", L.T("PatrolPickBag")))
        {
            if (ImGui.IsWindowAppearing()) ReadPatrolBags();
            if (patrolBagItems.Length == 0)
                ImGui.TextWrapped(L.T(patrolBagsLoaded ? "PatrolBagsEmpty" : "PatrolBagsUnavailable"));
            using (pi.UiBuilder.DefaultFontHandle?.Push())
            {
                foreach (var (id, name) in patrolBagItems)
                {
                    if (ImGui.Selectable($"{name}  ({id})###bag{id}", id == patrolInputId))
                    {
                        patrolInputId = (int)id;
                        patrolInputName = name;
                    }
                }
            }
            ImGui.EndCombo();
        }
        if (ImGui.InputInt(Field("PatrolItemId"), ref patrolInputId, 0, 0))
            patrolInputName = patrolInputId > 0 ? MarketableName((uint)patrolInputId) : null;
        var candidate = (uint)Math.Max(0, patrolInputId);
        if (candidate > 0)
        {
            if (patrolInputName == null) ImGui.TextWrapped(L.T("PatrolNotMarketable"));
            else
            {
                using var gameFont = pi.UiBuilder.DefaultFontHandle?.Push();
                ImGui.TextUnformatted(patrolInputName);
            }
        }
        bool registered = candidate != 0 && config.PatrolItemIds.Contains(candidate);
        ImGui.BeginDisabled(patrolInputName == null || registered);
        if (ImGui.Button(L.Label(registered ? "PatrolAlreadyAdded" : "PatrolAdd")) && patrolInputName != null)
        {
            config.PatrolItemIds.Add(candidate);
            registeredPatrolNames[candidate] = patrolInputName;
            patrolPage = (config.PatrolItemIds.Count - 1) / PatrolRowsPerPage;
            persistence.Changed();
        }
        ImGui.EndDisabled();
        ImGui.Separator();
        DrawRegisteredPatrolItems();
        ImGui.EndDisabled();
        ImGui.EndTabItem();
    }

    private void DrawRegisteredPatrolItems()
    {
        var ids = config.PatrolItemIds;
        ImGui.TextWrapped(L.T("PatrolRegistered", ids.Count));
        var lastPage = Math.Max(0, (ids.Count - 1) / PatrolRowsPerPage);
        patrolPage = Math.Clamp(patrolPage, 0, lastPage);
        if (lastPage > 0)
        {
            ImGui.BeginDisabled(patrolPage == 0);
            if (ImGui.Button("<###PatrolPrevious")) patrolPage--;
            ImGui.EndDisabled();
            ImGui.SameLine(); ImGui.TextUnformatted($"{patrolPage + 1} / {lastPage + 1}");
            ImGui.SameLine(); ImGui.BeginDisabled(patrolPage == lastPage);
            if (ImGui.Button(">###PatrolNext")) patrolPage++;
            ImGui.EndDisabled();
        }
        var start = patrolPage * PatrolRowsPerPage;
        var end = Math.Min(ids.Count, start + PatrolRowsPerPage);
        for (var i = start; i < end; i++)
        {
            var id = ids[i];
            if (!registeredPatrolNames.TryGetValue(id, out var name))
                registeredPatrolNames[id] = name = MarketableName(id) ?? "";
            ImGui.PushID((int)id);
            bool remove = ImGui.SmallButton(L.Label("PatrolRemove"));
            ImGui.SameLine();
            using (pi.UiBuilder.DefaultFontHandle?.Push())
                ImGui.TextWrapped($"{name}  ({id})");
            ImGui.PopID();
            if (remove)
            {
                ids.RemoveAt(i);
                registeredPatrolNames.Remove(id);
                persistence.Changed();
                break;
            }
        }
    }

    private string? MarketableName(uint id) => MarketableName(data.GetExcelSheet<Item>(), id);

    private static string? MarketableName(Lumina.Excel.ExcelSheet<Item> items, uint id)
    {
        var row = items.GetRowOrDefault(id);
        return row is { IsUntradable: false } item && item.ItemSearchCategory.RowId != 0 ? item.Name.ToString() : null;
    }

    // Capture only when the picker is opened. Each character has four normal bags.
    private void ReadPatrolBags()
    {
        patrolBagItems = [];
        patrolBagsLoaded = false;
        if (!client.IsLoggedIn) return;
        var inventory = InventoryManager.Instance();
        if (inventory == null) return;
        var ids = new HashSet<uint>();
        foreach (var type in InventoryScopes.PlayerBags)
        {
            var bag = inventory->GetInventoryContainer(type);
            if (bag == null || !bag->IsLoaded || bag->Items == null || bag->Size is <= 0 or > 140) return;
            for (var i = 0; i < bag->Size; i++)
            {
                var slot = bag->GetInventorySlot(i);
                if (slot == null || slot->IsSymbolic || slot->ItemId == 0 || slot->Quantity <= 0 ||
                    slot->SpiritbondOrCollectability != 0 || (slot->Flags & ~InventoryItem.ItemFlags.HighQuality) != 0) continue;
                ids.Add(slot->ItemId);
            }
        }
        var items = data.GetExcelSheet<Item>();
        patrolBagItems = ids.Select(id => (Id: id, Name: MarketableName(items, id)))
            .Where(x => x.Name != null).Select(x => (x.Id, Name: x.Name!))
            .OrderBy(x => x.Name, StringComparer.CurrentCulture).ThenBy(x => x.Id).ToArray();
        patrolBagsLoaded = true;
    }
}
