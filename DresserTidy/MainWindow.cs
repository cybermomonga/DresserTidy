using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Textures;
using Dalamud.Interface.Windowing;
using ECommons.Configuration;
using ECommons.GameHelpers;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace DresserTidy;

public class MainWindow : Window
{
    int tab;
    bool themePushed;
    string filter = "";

    public MainWindow() : base("DresserTidy###DresserTidyMain", ImGuiWindowFlags.NoScrollbar)
    {
        SizeConstraints = new() { MinimumSize = new(500, 560), MaximumSize = new(1000, 1600) };
        Size = new(560, 720);
        SizeCondition = ImGuiCond.FirstUseEver;
    }

    static Plugin P => Plugin.P;
    static Config C => Plugin.C;

    public override void PreDraw() { Ui.PushTheme(); themePushed = true; }
    public override void PostDraw() { if (themePushed) Ui.PopTheme(); themePushed = false; }

    public override void Draw()
    {
        DrawHeader();
        DrawStatusCard();

        var scan = P.Scan;
        if (scan == null) { DrawEmpty(); return; }

        tab = Ui.Segmented("tab", tab,
            (FontAwesomeIcon.Archive, $"キャビネットへ  {scan.Cabinet.Count(x => x.Selected)}/{scan.Cabinet.Count}"),
            (FontAwesomeIcon.LayerGroup, $"セット化  {scan.Sets.Count(x => x.Selected)}/{scan.Sets.Count}"),
            (FontAwesomeIcon.Undo, $"ドレッサーへ  {scan.Returns.Count(x => x.Selected)}/{scan.Returns.Count}"),
            (FontAwesomeIcon.ListUl, "ログ"));

        if (tab < 3) DrawListToolbar(scan);

        ImGui.BeginChild("list", new Vector2(0, -52), false);
        switch (tab)
        {
            case 0: DrawCabinetList(scan); break;
            case 1: DrawSetList(scan); break;
            case 2: DrawReturnList(scan); break;
            case 3: DrawLog(); break;
        }
        ImGui.EndChild();

        DrawFooter(scan);
    }

    // ------------------------------------------------------------------
    void DrawHeader()
    {
        Ui.Icon(FontAwesomeIcon.Tshirt, Ui.Accent);
        ImGui.SameLine();
        ImGui.SetCursorPosY(ImGui.GetCursorPosY() - 3);
        Ui.Title("Dresser Tidy");
        var ex = P.Executor;
        if (ex.Running) Ui.PillRight("実行中", Ui.Accent);
        else if (ex.Total > 0 && ex.Failed > 0) Ui.PillRight("一部失敗", Ui.Warn);
        else if (ex.Total > 0) Ui.PillRight("完了", Ui.Ok);
        else Ui.PillRight("待機", Ui.Muted);
        Ui.TextMuted("宿屋でミラージュドレッサーと愛蔵品キャビネットを一度ずつ開いてからスキャン");
        ImGui.Dummy(new Vector2(0, 2));
    }

    void DrawStatusCard()
    {
        var scan = P.Scan;
        var ex = P.Executor;
        Ui.Card("status", () =>
        {
            Ui.Stats(
                ("ドレッサー", Scanner.DresserLoaded ? $"{scan?.DresserUsed ?? 0} / 800" : "未読込", Scanner.DresserLoaded ? null : Ui.Warn),
                ("キャビネット", Scanner.CabinetLoaded ? "読込済み" : "未読込", Scanner.CabinetLoaded ? Ui.Ok : Ui.Warn),
                ("鞄の空き", Player.Available ? Scanner.FreeBagSlots().ToString() : "—", null),
                ("重複(収納済)", scan == null ? "—" : scan.AlreadyInCabinet.ToString(), Ui.Muted));

            if (ex.Running || ex.Total > 0)
            {
                ImGui.Dummy(new Vector2(0, 2));
                Ui.Progress(ex.Total == 0 ? 0 : (float)(ex.Done + ex.Failed) / ex.Total,
                    $"{ex.Status}   ·   成功 {ex.Done}  失敗 {ex.Failed}");
            }
        }, ex.Running ? Ui.Accent : null);
    }

    void DrawEmpty()
    {
        ImGui.Dummy(new Vector2(0, 30));
        var ready = Scanner.DresserLoaded;
        if (!ready) ImGui.BeginDisabled();
        if (Ui.PrimaryButton("スキャン", FontAwesomeIcon.Search, Ui.Accent)) P.DoScan();
        if (!ready) ImGui.EndDisabled();
        if (!ready) Ui.TextMuted("ミラージュドレッサーを開くとスキャンできます");
    }

    void DrawListToolbar(Scanner.Result scan)
    {
        ImGui.SetNextItemWidth(ImGui.GetContentRegionAvail().X - 250);
        ImGui.InputTextWithHint("##filter", "名前で絞り込み", ref filter, 64);
        ImGui.SameLine();
        if (Ui.GhostButton("全選択"))
        {
            if (tab == 0) foreach (var c in VisibleCabinet(scan)) c.Selected = true;
            else if (tab == 2) foreach (var x in VisibleReturns(scan)) x.Selected = true;
            else foreach (var s in VisibleSets(scan)) s.Selected = true;
        }
        ImGui.SameLine();
        if (Ui.GhostButton("安全なものだけ"))
        {
            if (tab == 0) foreach (var c in VisibleCabinet(scan)) c.Selected = !c.Loc.Risky;
            else if (tab == 2) foreach (var x in VisibleReturns(scan)) x.Selected = !x.Loc.Risky;
            else foreach (var s in VisibleSets(scan)) s.Selected = !s.Risky;
        }
        ImGui.SameLine();
        if (Ui.GhostButton("解除"))
        {
            if (tab == 0) foreach (var c in VisibleCabinet(scan)) c.Selected = false;
            else if (tab == 2) foreach (var x in VisibleReturns(scan)) x.Selected = false;
            else foreach (var s in VisibleSets(scan)) s.Selected = false;
        }
    }

    IEnumerable<CabinetCandidate> VisibleCabinet(Scanner.Result s) =>
        s.Cabinet.Where(x => filter.Length == 0 || x.Name.Contains(filter, System.StringComparison.OrdinalIgnoreCase));
    IEnumerable<ReturnCandidate> VisibleReturns(Scanner.Result s) =>
        s.Returns.Where(x => filter.Length == 0 || x.Name.Contains(filter, System.StringComparison.OrdinalIgnoreCase));
    IEnumerable<SetCandidate> VisibleSets(Scanner.Result s) =>
        s.Sets.Where(x => filter.Length == 0 || x.Name.Contains(filter, System.StringComparison.OrdinalIgnoreCase)
            || x.Pieces.Any(p => p != null && Data.ItemName(p.ItemId).Contains(filter, System.StringComparison.OrdinalIgnoreCase)));

    // ------------------------------------------------------------------
    void DrawCabinetList(Scanner.Result scan)
    {
        var list = VisibleCabinet(scan).ToList();
        if (list.Count == 0) { Ui.TextMuted("キャビネットに移せるものはありません"); return; }

        foreach (var grp in list.GroupBy(x => x.Loc.Source))
        {
            Ui.SectionLabel($"{grp.First().Loc.Where}  ·  {grp.Count()}");
            Ui.Card($"cab{grp.Key}", () =>
            {
                foreach (var c in grp)
                {
                    ImGui.PushID($"c{c.Loc.ItemId}");
                    Ui.Toggle("sel", ref c.Selected);
                    ImGui.SameLine();
                    ItemIcon(c.Loc.ItemId, 28);
                    ImGui.SameLine();
                    ImGui.AlignTextToFramePadding();
                    ImGui.TextUnformatted(c.Name);
                    DrawWarnings(c.Loc.Warnings());
                    DrawResult(c.Result);
                    ImGui.PopID();
                }
            });
        }
    }

    void DrawSetList(Scanner.Result scan)
    {
        var list = VisibleSets(scan).ToList();
        if (list.Count == 0) { Ui.TextMuted("まとめられるセットはありません"); return; }

        foreach (var s in list)
        {
            Ui.Card($"set{s.SetId}", () =>
            {
                ImGui.PushID($"s{s.SetId}");
                Ui.Toggle("sel", ref s.Selected);
                ImGui.SameLine();
                ItemIcon(s.SetId, 32);
                ImGui.SameLine();
                ImGui.BeginGroup();
                ImGui.TextUnformatted(s.Name);
                Ui.TextMuted(s.ExistingIndex >= 0 ? $"既存のセットに {s.PieceCount} 点追加" : $"新規セット · {s.PieceCount} 点");
                ImGui.EndGroup();
                DrawResult(s.Result);

                // パーツ (アイコン並び)
                ImGui.Dummy(new Vector2(0, 0));
                for (var i = 0; i < Data.SetSlots; i++)
                {
                    var p = s.Pieces[i];
                    if (p == null) continue;
                    ItemIcon(p.ItemId, 26);
                    if (ImGui.IsItemHovered())
                    {
                        var w = p.Warnings();
                        ImGui.SetTooltip($"[{Data.SlotNames[i]}] {Data.ItemName(p.ItemId)}\n場所: {p.Where}{(w.Count > 0 ? "\n⚠ " + string.Join(" / ", w) : "")}");
                    }
                    if (p.Risky)
                    {
                        var min = ImGui.GetItemRectMin();
                        ImGui.GetWindowDrawList().AddCircleFilled(min + new Vector2(23, 3), 4, ImGui.GetColorU32(Ui.Warn));
                    }
                    ImGui.SameLine(0, 4);
                }
                ImGui.NewLine();
                if (s.Risky) DrawWarnings(s.Pieces.Where(p => p != null).SelectMany(p => p.Warnings()).Distinct().ToList(), newLine: true);
                ImGui.PopID();
            });
        }
    }

    void DrawReturnList(Scanner.Result scan)
    {
        var list = VisibleReturns(scan).ToList();
        if (list.Count == 0) { Ui.TextMuted("鞄/アーマリーに余っているセットパーツはありません"); return; }
        Ui.TextMuted("キャビネットに入らず、セットも揃わないパーツをそのままドレッサーへ戻します");
        foreach (var grp in list.GroupBy(x => x.Loc.Source))
        {
            Ui.SectionLabel($"{grp.First().Loc.Where}  ·  {grp.Count()}");
            Ui.Card($"ret{grp.Key}", () =>
            {
                foreach (var c in grp)
                {
                    ImGui.PushID($"r{c.Loc.ItemId}");
                    Ui.Toggle("sel", ref c.Selected);
                    ImGui.SameLine();
                    ItemIcon(c.Loc.ItemId, 28);
                    ImGui.SameLine();
                    ImGui.AlignTextToFramePadding();
                    ImGui.TextUnformatted(c.Name);
                    DrawWarnings(c.Loc.Warnings());
                    DrawResult(c.Result);
                    ImGui.PopID();
                }
            });
        }
    }

    void DrawLog()
    {
        var log = P.Executor.Log;
        if (log.Count == 0) { Ui.TextMuted("まだ何も実行していません"); return; }
        Ui.Card("log", () =>
        {
            foreach (var l in log)
                ImGui.TextColored(l.StartsWith("✓") ? Ui.Text : l.StartsWith("  ") ? Ui.Muted : Ui.Danger, l);
        });
    }

    void DrawFooter(Scanner.Result scan)
    {
        var ex = P.Executor;
        var w = ImGui.GetContentRegionAvail().X;
        if (ex.Running)
        {
            if (Ui.PrimaryButton("停止", FontAwesomeIcon.Stop, Ui.Danger)) ex.Stop();
            return;
        }
        var nCab = scan.Cabinet.Count(x => x.Selected && x.Result != "完了");
        var nSet = scan.Sets.Count(x => x.Selected && x.Result != "完了");
        var nRet = scan.Returns.Count(x => x.Selected && x.Result != "完了");
        var nRisky = scan.Cabinet.Count(x => x.Selected && x.Loc.Risky) + scan.Sets.Count(x => x.Selected && x.Risky)
                   + scan.Returns.Count(x => x.Selected && x.Loc.Risky);

        if (Ui.PrimaryButton("再スキャン", FontAwesomeIcon.Sync, Ui.SurfaceHi, w * 0.3f - 4))
            P.DoScan();
        ImGui.SameLine();
        var body = $"実行  キャビネット {nCab} / セット {nSet} / 戻す {nRet}";
        var label = nRisky > 0 ? $"{body}  (注意 {nRisky})" : body;
        var can = nCab + nSet + nRet > 0 && Scanner.DresserLoaded;
        if (!can) ImGui.BeginDisabled();
        if (Ui.PrimaryButton(label, FontAwesomeIcon.Play, nRisky > 0 ? Ui.Warn : Ui.Accent, w * 0.7f))
            ex.Start(scan.Cabinet.Where(x => x.Selected && x.Result != "完了"), scan.Sets.Where(x => x.Selected && x.Result != "完了"),
                scan.Returns.Where(x => x.Selected && x.Result != "完了"));
        if (!can) ImGui.EndDisabled();
    }

    // ------------------------------------------------------------------
    static void ItemIcon(uint itemId, float size)
    {
        var icon = Data.ItemIcon(itemId);
        if (icon == 0) { ImGui.Dummy(new Vector2(size)); return; }
        var tex = Svc.Texture.GetFromGameIcon(new GameIconLookup(icon)).GetWrapOrEmpty();
        ImGui.Image(tex.Handle, new Vector2(size));
    }

    static void DrawWarnings(List<string> w, bool newLine = false)
    {
        if (w.Count == 0) return;
        foreach (var x in w)
        {
            if (!newLine) ImGui.SameLine();
            newLine = false;
            ImGui.SetCursorPosY(ImGui.GetCursorPosY() + 2);
            Ui.Pill(x, Ui.Warn, false);
        }
    }

    static void DrawResult(string r)
    {
        if (string.IsNullOrEmpty(r)) return;
        var col = r == "完了" || r == "済" ? Ui.Ok : Ui.Danger;
        Ui.PillRight(r, col);
    }
}
