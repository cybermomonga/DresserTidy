using ECommons.Logging;
using ECommons.UIHelpers.AddonMasterImplementations;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Client.UI.Agent;
using ECommons.Automation.UIInput;
using FFXIVClientStructs.FFXIV.Component.GUI;
using System;
using System.Linq;
using static ECommons.GenericHelpers;

namespace DresserTidy;

/// ゲームUIの操作
public static unsafe class Game
{
    // ---- 所持品のコンテキストメニュー ----
    static uint VisibleAddonId(params string[] names)
    {
        foreach (var name in names)
            if (TryGetAddonByName<AtkUnitBase>(name, out var a) && a->IsVisible) return a->Id;
        return 0;
    }

    static readonly string[] InvAddons = ["InventoryExpansion", "InventoryLarge", "Inventory", "InventoryGrid0E", "InventoryGrid0", "InventoryGrid"];

    /// fallback=true なら所持品ウィンドウが見つからなくてもドレッサーの画面を親にして開く
    public static bool OpenContextForSlot(Loc loc, bool fallback = false)
    {
        var addonId = loc.Source == Source.Armory ? VisibleAddonId("ArmouryBoard") : VisibleAddonId(InvAddons);
        if (addonId == 0 && fallback) addonId = VisibleAddonId("MiragePrismPrismBox");
        if (addonId == 0) return false;
        AgentInventoryContext.Instance()->OpenForItemSlot(loc.Type, loc.Slot, 0, addonId);
        return true;
    }

    public static string InventoryAddonsDebug()
    {
        var parts = new System.Collections.Generic.List<string>();
        foreach (var n in InvAddons.Append("ArmouryBoard").Append("MiragePrismPrismBox"))
        {
            if (TryGetAddonByName<AtkUnitBase>(n, out var a)) parts.Add($"{n}:{(a->IsVisible ? "表示" : "非表示")}");
        }
        return parts.Count == 0 ? "所持品系の画面なし" : string.Join(", ", parts);
    }

    public static bool TryGetContextMenu(out AtkUnitBase* addon) =>
        TryGetAddonByName("ContextMenu", out addon) && IsAddonReady(addon) && addon->IsVisible;

    /// キーワードを含むコンテキストメニュー項目を選ぶ
    public static bool SelectContextEntry(out string all, params string[] keys)
    {
        all = "";
        if (!TryGetContextMenu(out var addon)) return false;
        var entries = new AddonMaster.ContextMenu(addon).Entries;
        all = string.Join(" / ", entries.Select(x => x.Text));
        foreach (var e in entries)
        {
            var t = e.Text;
            if (keys.Any(k => t.Contains(k, StringComparison.OrdinalIgnoreCase)))
            {
                PluginLog.Information($"[Game] Context menu select '{t}'");
                return e.Select();
            }
        }
        return false;
    }

    static DateTime lastInvOpen = DateTime.MinValue;
    /// 所持品 / アーマリーのウィンドウが無ければ開く
    public static void EnsureInventoryOpen(Source src)
    {
        if ((DateTime.UtcNow - lastInvOpen).TotalSeconds < 3) return;
        lastInvOpen = DateTime.UtcNow;
        var id = src == Source.Armory ? AgentId.ArmouryBoard : AgentId.Inventory;
        var agent = AgentModule.Instance()->GetAgentByInternalId(id);
        if (agent != null && !agent->IsAgentActive()) agent->Show();
    }

    public static void CloseContextMenu()
    {
        if (TryGetContextMenu(out var addon)) addon->Close(true);
    }

    static DateTime lastYes = DateTime.MinValue;
    static DateTime yesSeen = DateTime.MinValue;
    /// SelectYesno が出ていれば処理する (確認用チェックボックスがあれば先に ON)。出ていれば true
    public static bool TryClickYes(out string text)
    {
        text = null;
        if (!TryGetAddonByName<AddonSelectYesno>("SelectYesno", out var a) || !IsAddonReady(&a->AtkUnitBase) || !a->AtkUnitBase.IsVisible)
        {
            yesSeen = DateTime.MinValue;
            return false;
        }
        if (yesSeen == DateTime.MinValue) yesSeen = DateTime.UtcNow;
        if ((DateTime.UtcNow - yesSeen).TotalMilliseconds < 400) return true;      // 出た直後は待つ
        if ((DateTime.UtcNow - lastYes).TotalMilliseconds < 700) return true;
        lastYes = DateTime.UtcNow;
        var m = new AddonMaster.SelectYesno(a) { RespectDisabledButtons = true };
        text = m.Text;
        var cb = a->ConfirmCheckBox;
        if (cb != null && cb->AtkComponentButton.AtkComponentBase.OwnerNode != null
            && cb->AtkComponentButton.AtkComponentBase.OwnerNode->AtkResNode.IsVisible() && !cb->IsChecked)
        {
            cb->SetChecked(true);
            cb->ClickCheckBox(&a->AtkUnitBase);
            cb->SetChecked(true);
            text += " [確認チェックON]";
            return true;
        }
        if (a->YesButton != null && !a->YesButton->IsEnabled) { text += " [はい が無効]"; return true; }
        m.Yes();
        return true;
    }

    public static bool DresserWindowOpen => VisibleAddonId("MiragePrismPrismBox") != 0;

    public static bool InEvent => Svc.Condition[Dalamud.Game.ClientState.Conditions.ConditionFlag.OccupiedInEvent]
                               || Svc.Condition[Dalamud.Game.ClientState.Conditions.ConditionFlag.OccupiedInQuestEvent];

    public static void CloseDresser()
    {
        if (TryGetAddonByName<AtkUnitBase>("MiragePrismPrismBox", out var a) && a->IsVisible)
        {
            PluginLog.Information("[Game] Close dresser");
            a->Close(true);
        }
    }

    /// 近くのミラージュドレッサーに話しかける
    public static bool OpenDresser()
    {
        var obj = Svc.Objects
            .Where(o => o.ObjectKind == Dalamud.Game.ClientState.Objects.Enums.ObjectKind.EventObj
                && (o.Name.TextValue.Contains("ミラージュドレッサー") || o.Name.TextValue.Contains("Glamour Dresser", StringComparison.OrdinalIgnoreCase)))
            .OrderBy(o => Svc.Objects.LocalPlayer == null ? 0 : System.Numerics.Vector3.Distance(o.Position, Svc.Objects.LocalPlayer.Position))
            .FirstOrDefault();
        if (obj == null) return false;
        PluginLog.Information($"[Game] Interact {obj.Name}");
        FFXIVClientStructs.FFXIV.Client.Game.Control.TargetSystem.Instance()->InteractWithObject(
            (FFXIVClientStructs.FFXIV.Client.Game.Object.GameObject*)obj.Address, false);
        return true;
    }

    // ---- セット化画面 (MiragePrismPrismSetConvert) ----
    public static bool OpenSetConvert(Loc piece)
    {
        var agent = AgentMiragePrismPrismSetConvert.Instance();
        if (agent == null) return false;
        var prismBox = VisibleAddonId("MiragePrismPrismBox");
        var ok = agent->Open(piece.ItemId, piece.Type, piece.Slot, 0, (ushort)prismBox, true);
        PluginLog.Information($"[Game] SetConvert.Open({piece.ItemId}, {piece.Type}, {piece.Slot}, box={prismBox}) = {ok}");
        return ok;
    }

    public static bool SetConvertAddon(out AddonMaster.MiragePrismPrismSetConvert m)
    {
        m = null;
        if (!TryGetAddonByName<AtkUnitBase>("MiragePrismPrismSetConvert", out var a) || !IsAddonReady(a) || !a->IsVisible) return false;
        m = new AddonMaster.MiragePrismPrismSetConvert(a);
        return true;
    }

    public static bool SetConvertConfirm(out AddonMaster.MiragePrismPrismSetConvertC m)
    {
        m = null;
        if (!TryGetAddonByName<AtkUnitBase>("MiragePrismPrismSetConvertC", out var a) || !IsAddonReady(a) || !a->IsVisible) return false;
        m = new AddonMaster.MiragePrismPrismSetConvertC(a);
        return true;
    }

    public static AgentMiragePrismPrismSetConvert.AgentData* SetConvertData()
    {
        var agent = AgentMiragePrismPrismSetConvert.Instance();
        return agent == null || !agent->IsAgentActive() ? null : agent->Data;
    }

    public static bool SetConvertReady(out AgentMiragePrismPrismSetConvert.AgentData* data)
    {
        data = null;
        var agent = AgentMiragePrismPrismSetConvert.Instance();
        if (agent == null || !agent->IsAgentActive() || agent->Data == null) return false;
        data = agent->Data;
        return data->State == SetConvertAddonState.Ready;
    }

    public static void CloseSetConvert()
    {
        var agent = AgentMiragePrismPrismSetConvert.Instance();
        if (agent != null && agent->IsAgentActive()) agent->Hide();
    }
}
