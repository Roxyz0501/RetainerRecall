using Dalamud.Bindings.ImGui;
using Dalamud.Game.Gui.ContextMenu;
using FFXIVClientStructs.FFXIV.Client.Game;

namespace RetainerRecall;

public sealed unsafe partial class Plugin
{
    private int selectedList;
    private string listName = "";
    private bool confirmDelete;

    private void ListsChanged()
    {
        config.InvalidatePatrolTargets();
        persistence.Changed();
    }

    private bool RegisterItem(PatrolList list, uint id, string name)
    {
        if (disposed || patrol.Active || id == 0 || !config.PatrolLists.Contains(list) || list.Items.Contains(id)) return false;
        list.Items.Add(id);
        registeredPatrolNames[id] = name;
        if (config.PatrolLists[selectedList] == list) patrolPage = (list.Items.Count - 1) / PatrolRowsPerPage;
        ListsChanged();
        return true;
    }

    private void OnInventoryMenu(IMenuOpenedArgs args)
    {
        if (disposed || patrol.Active || listing.Busy || run.Running ||
            args.Target is not MenuTargetInventory { TargetItem: { } item } ||
            !InventoryScopes.PlayerBags.Contains((InventoryType)item.ContainerType) ||
            item.SpiritbondOrCollectability != 0 || item.IsCollectable || item.IsCompanyCrestApplied || item.IsRelic) return;
        var id = item.ItemId;
        if (id == 0 || MarketableName(id) is not { } name) return;
        args.AddMenuItem(new MenuItem
        {
            Name = L.T("ListMenu"), UseDefaultPrefix = true, IsSubmenu = true,
            OnClicked = click =>
            {
                if (!disposed && !patrol.Active) click.OpenSubmenu(ListChoices(id, name));
            }
        });
    }

    private MenuItem[] ListChoices(uint id, string name) => config.PatrolLists.Select(list =>
    {
        bool duplicate = list.Items.Contains(id);
        return new MenuItem
        {
            Name = duplicate ? $"{list.Name} ({L.T("PatrolAlreadyAdded")})" : list.Name,
            IsEnabled = !duplicate,
            OnClicked = _ =>
            {
                if (RegisterItem(list, id, name))
                    chat.Print($"[Retainer Listing Helper] {L.T("ListAdded", name, list.Name)}");
            }
        };
    }).ToArray();

    private void DrawListPicker()
    {
        var lists = config.PatrolLists;
        var current = lists[selectedList];
        ImGui.SetNextItemWidth(ImGui.GetContentRegionAvail().X * .38f);
        using (pi.UiBuilder.DefaultFontHandle?.Push())
        {
            if (ImGui.BeginCombo("###PatrolLists", current.Name))
            {
                for (int i = 0; i < lists.Count; i++)
                    if (ImGui.Selectable($"{lists[i].Name}  ({lists[i].Items.Count})###list{i}", i == selectedList))
                    {
                        selectedList = i;
                        current = lists[i];
                        patrolPage = 0;
                    }
                ImGui.EndCombo();
            }
        }
        ImGui.SameLine();
        if (Check("ListEnabled", ref current.Enabled)) ListsChanged();
        ImGui.SameLine();
        if (ImGui.Button(L.Label("ListManage")))
        {
            listName = current.Name;
            confirmDelete = false;
            ImGui.OpenPopup("ListEditor");
        }
        if (!ImGui.BeginPopup("ListEditor")) return;
        if (patrol.Active) { ImGui.CloseCurrentPopup(); ImGui.EndPopup(); return; }
        if (confirmDelete)
        {
            ImGui.TextWrapped(L.T("ListConfirm", current.Name, current.Items.Count));
            if (ImGui.Button(L.Label("ListDelete")))
            {
                lists.RemoveAt(selectedList);
                selectedList = Math.Min(selectedList, lists.Count - 1);
                patrolPage = 0;
                registeredPatrolNames.Clear();
                ListsChanged();
                ImGui.CloseCurrentPopup();
            }
            ImGui.SameLine();
            if (ImGui.Button(L.Label("ListCancel"))) confirmDelete = false;
        }
        else
        {
            ImGui.TextUnformatted(L.T("ListName"));
            using (pi.UiBuilder.DefaultFontHandle?.Push())
                ImGui.InputText("###ListName", ref listName, 193);
            var name = listName.Trim();
            ImGui.BeginDisabled(!config.CanName(name));
            if (ImGui.Button(L.Label("ListNew")))
            {
                lists.Add(new PatrolList { Name = name });
                selectedList = lists.Count - 1;
                patrolPage = 0;
                ListsChanged();
                ImGui.CloseCurrentPopup();
            }
            ImGui.EndDisabled();
            ImGui.SameLine();
            ImGui.BeginDisabled(name == current.Name || !config.CanName(name, current));
            if (ImGui.Button(L.Label("ListRename")))
            {
                current.Name = name;
                ListsChanged();
                ImGui.CloseCurrentPopup();
            }
            ImGui.EndDisabled();
            ImGui.SameLine();
            ImGui.BeginDisabled(lists.Count == 1);
            if (ImGui.Button(L.Label("ListDelete"))) confirmDelete = true;
            ImGui.EndDisabled();
        }
        ImGui.EndPopup();
    }
}
