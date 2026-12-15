using ECommons.Logging;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.UI;
using ECommons.Automation.UIInput;
using System;
using System.Collections.Generic;
using System.Linq;

namespace DresserTidy;

/// 選択された候補を1件ずつ処理する
public unsafe class Executor
{
    abstract class Job
    {
        public abstract string Label { get; }
        /// true で完了 (成功/失敗とも)
        public abstract bool Step(Executor ex);
        /// ドレッサーのデータが読み込まれている必要があるか
        public virtual bool NeedsDresser => true;
    }

    readonly LinkedList<Job> queue = new();
    Job current;
    int phase;
    DateTime phaseSince;
    DateTime lastAction = DateTime.MinValue;

    public bool Running => current != null || queue.Count > 0;
    public int Total { get; private set; }
    public int Done { get; private set; }
    public int Failed { get; private set; }
    public string Status { get; private set; } = "";
    public List<string> Log { get; } = [];

    public void Start(IEnumerable<CabinetCandidate> cabinet, IEnumerable<SetCandidate> sets, IEnumerable<ReturnCandidate> returns)
    {
        queue.Clear();
        foreach (var c in cabinet) queue.AddLast(new CabinetJob(c));
        var setList = sets.ToList();
        var hq = setList.SelectMany(x => x.Pieces).Where(p => p != null && p.Hq).Select(p => p.ItemId).Distinct().ToList();
        if (hq.Count > 0) queue.AddLast(new LowerQualityJob(hq));
        foreach (var s in setList) queue.AddLast(new SetJob(s));
        foreach (var r in returns) queue.AddLast(new ReturnJob(r.Loc.ItemId, r));
        Total = queue.Count;
        Done = Failed = 0;
        Log.Clear();
        current = null;
        Status = Total == 0 ? "選択されたものがありません" : "開始";
    }

    public void Stop()
    {
        queue.Clear();
        current = null;
        Game.CloseSetConvert();
        Status = "停止しました";
    }

    /// 取り出したけど行き先が無くなったものをドレッサーへ戻す (キューの先頭に積む)
    void EnqueueReturn(uint itemId)
    {
        if (Scanner.FindInBags(itemId) == null) return;
        if (queue.Any(j => j is ReturnJob r && r.ItemId == itemId)) return;
        queue.AddFirst(new ReturnJob(itemId, null));
        Total++;
    }

    void Next(int p) { phase = p; phaseSince = DateTime.UtcNow; }
    TimeSpan InPhase => DateTime.UtcNow - phaseSince;
    bool Throttle(int ms)
    {
        if ((DateTime.UtcNow - lastAction).TotalMilliseconds < ms) return false;
        lastAction = DateTime.UtcNow;
        return true;
    }

    void Finish(bool ok, string msg)
    {
        if (ok) Done++; else Failed++;
        var line = $"{(ok ? "✓" : "✗")} {current.Label}: {msg}";
        Log.Add(line);
        PluginLog.Information($"[Executor] {line}");
    }

    void Note(string msg)
    {
        Log.Add($"  · {msg}");
        PluginLog.Information($"[Executor]   {msg}");
    }

    public void Tick()
    {
        if (!Running) return;
        if (current == null)
        {
            if (queue.First!.Value.NeedsDresser && !Scanner.DresserLoaded) { Status = "ドレッサーを開いてください"; return; }
            current = queue.First!.Value;
            queue.RemoveFirst();
            Next(0);
            restoreTries = 0;
        }
        if (current.NeedsDresser && !Scanner.DresserLoaded) { Status = "ドレッサーを開いてください"; return; }
        Status = $"[{Done + Failed + 1}/{Total}] {current.Label}";
        try
        {
            if (current.Step(this)) current = null;
        }
        catch (Exception e)
        {
            PluginLog.Error(e.ToString());
            Finish(false, e.Message);
            current = null;
        }
        if (!Running)
        {
            Game.CloseSetConvert();
            Status = $"完了: 成功 {Done} / 失敗 {Failed}";
        }
    }

    // ------------------------------------------------------------------
    int restoreTries;
    DateTime restoreAt;

    /// ドレッサーから取り出して鞄に入るのを待つ共通処理。true=鞄にある
    bool RestoreFromDresser(uint itemId, ref bool requested, out string error)
    {
        error = null;
        if (Scanner.FindInBags(itemId) != null) return true;
        var idx = Scanner.FindDresserIndex(itemId);
        if (idx < 0) { error = "ドレッサーに見つからない"; return false; }
        if (requested)
        {
            // 送ったのに来ない → もう一度
            if ((DateTime.UtcNow - restoreAt).TotalSeconds > 6) requested = false;
            return false;
        }
        if (!Throttle(Plugin.C.ActionDelayMs)) return false;
        if (Scanner.FreeBagSlots() < 1) { error = "鞄に空きがない"; return false; }
        if (MirageManager.Instance()->RestorePrismBoxItem((uint)idx))
        {
            requested = true;
            restoreAt = DateTime.UtcNow;
            return false;
        }
        // 一時的に弾かれることがあるので少し待って再試行
        restoreTries++;
        if (restoreTries < 4)
        {
            lastAction = DateTime.UtcNow.AddMilliseconds(1200);
            return false;
        }
        error = "取り出せない (" + Scanner.DiagnoseRestore(itemId) + ")";
        return false;
    }

    class CabinetJob(CabinetCandidate c) : Job
    {
        bool restoreRequested;
        public override string Label => $"キャビネット ← {c.Name}";

        public override bool Step(Executor ex)
        {
            switch (ex.phase)
            {
                case 0: // 鞄に用意
                    if (!Scanner.CabinetLoaded) { ex.Status = "愛蔵品キャビネットを一度開いてください"; return false; }
                    if (Scanner.InCabinet(c.CabinetId)) { ex.Finish(true, "既に収納済み"); c.Result = "済"; return true; }
                    if (ex.RestoreFromDresser(c.Loc.ItemId, ref restoreRequested, out var err)) { ex.Next(1); return false; }
                    if (err != null) { ex.Finish(false, err); c.Result = "失敗"; return true; }
                    if (ex.InPhase.TotalSeconds > 20) { ex.Finish(false, "ドレッサーからの取り出し待ちタイムアウト"); c.Result = "失敗"; return true; }
                    return false;

                case 1: // 収納
                    if (!ex.Throttle(Plugin.C.ActionDelayMs)) return false;
                    if (!UIState.Instance()->Cabinet.StoreCabinetItem(c.CabinetId))
                    {
                        ex.Finish(false, "キャビネット収納に失敗"); c.Result = "失敗";
                        if (c.Loc.Source == Source.Dresser) ex.EnqueueReturn(c.Loc.ItemId);
                        return true;
                    }
                    ex.Next(2);
                    return false;

                case 2: // 反映待ち
                    if (Scanner.InCabinet(c.CabinetId)) { ex.Finish(true, "収納しました"); c.Result = "完了"; return true; }
                    if (ex.InPhase.TotalSeconds > 10)
                    {
                        ex.Finish(false, "収納の反映待ちタイムアウト"); c.Result = "失敗";
                        if (c.Loc.Source == Source.Dresser) ex.EnqueueReturn(c.Loc.ItemId);
                        return true;
                    }
                    return false;
            }
            return true;
        }
    }

    class SetJob(SetCandidate s) : Job
    {
        int pieceIdx;
        int menuTries;
        int yesClicks;
        int checkTries;
        DateTime waitDirect;
        bool restoreRequested;
        public override string Label => $"{(s.ExistingIndex >= 0 ? "セットに追加" : "セット化")} {s.Name}";

        IEnumerable<int> Slots => Enumerable.Range(0, Data.SetSlots).Where(i => s.Pieces[i] != null);

        /// 失敗時: 取り出したパーツをドレッサーへ戻す
        bool Fail(Executor ex, string msg)
        {
            if (Game.SetConvertAddon(out var m)) m.Close();
            Game.CloseContextMenu();
            var back = Slots.Select(i => s.Pieces[i]).Where(p => Scanner.FindInBags(p.ItemId) != null).ToList();
            ex.Finish(false, back.Count > 0 ? $"{msg} → パーツ {back.Count}個をドレッサーへ戻します" : msg);
            s.Result = "失敗";
            foreach (var p in back) ex.EnqueueReturn(p.ItemId);
            return true;
        }

        public override bool Step(Executor ex)
        {
            switch (ex.phase)
            {
                case 0: // ドレッサーにあるパーツを全部鞄へ
                {
                    var need = Slots.Count(i => Scanner.FindInBags(s.Pieces[i].ItemId) == null);
                    if (need > Scanner.FreeBagSlots()) { ex.Finish(false, $"鞄の空きが足りない (必要 {need})"); s.Result = "失敗"; return true; }
                    ex.Next(1);
                    return false;
                }
                case 1:
                {
                    var slots = Slots.ToList();
                    if (pieceIdx >= slots.Count) { ex.Next(10); return false; }
                    var p = s.Pieces[slots[pieceIdx]];
                    if (ex.RestoreFromDresser(p.ItemId, ref restoreRequested, out var err))
                    {
                        pieceIdx++;
                        restoreRequested = false;
                        ex.restoreTries = 0;
                        ex.phaseSince = DateTime.UtcNow;
                        return false;
                    }
                    if (err != null) return Fail(ex, $"{Data.ItemName(p.ItemId)}: {err}");
                    if (ex.InPhase.TotalSeconds > 20) return Fail(ex, "取り出し待ちタイムアウト");
                    return false;
                }
                case 2: // まとめて幻影化の画面を開く (1回目は直接、駄目なら右クリックメニュー)
                {
                    if (!Game.DresserWindowOpen) { ex.Status = "ミラージュドレッサーのウィンドウを開いてください"; return false; }
                    if (Game.SetConvertAddon(out _)) { ex.Next(4); return false; }
                    if (!ex.Throttle(Plugin.C.ActionDelayMs)) return false;
                    var first = Slots.Select(i => Scanner.FindInBags(s.Pieces[i].ItemId)).FirstOrDefault(x => x != null);
                    if (first == null) return Fail(ex, "パーツが鞄に無い");
                    if (menuTries == 0)
                    {
                        menuTries++;
                        Game.OpenSetConvert(first);
                        waitDirect = DateTime.UtcNow;
                        return false;
                    }
                    if ((DateTime.UtcNow - waitDirect).TotalSeconds < 3) return false;
                    ex.Note("直接開けなかったので右クリックメニューで開きます");
                    if (!Game.OpenContextForSlot(first, true)) return Fail(ex, "右クリックメニューを開けない (" + Game.InventoryAddonsDebug() + ")");
                    ex.Next(3);
                    return false;
                }
                case 3:
                {
                    if (!Game.TryGetContextMenu(out _))
                    {
                        if (ex.InPhase.TotalSeconds > 3) { if (++menuTries > 3) return Fail(ex, "メニューが開かない"); ex.Next(2); }
                        return false;
                    }
                    if (!ex.Throttle(300)) return false;
                    if (!Game.SelectContextEntry(out var all, "まとめて幻影化", "Outfit"))
                    {
                        Game.CloseContextMenu();
                        return Fail(ex, $"「まとめて幻影化」の項目が無い [{all}]");
                    }
                    ex.Next(4);
                    return false;
                }
                case 4: // 幻影化画面の準備待ち
                {
                    if (!Game.SetConvertAddon(out var m))
                    {
                        if (ex.InPhase.TotalSeconds > 6) return Fail(ex, "まとめて幻影化の画面が開かない");
                        return false;
                    }
                    if (ex.InPhase.TotalMilliseconds < 800) return false;
                    var data = Game.SetConvertData();
                    if (data != null)
                    {
                        var sel = data->SelectedSetIndex < data->ItemSetCount ? data->ItemSets[(int)data->SelectedSetIndex].ItemId : 0;
                        if (sel != 0 && sel != s.SetId) ex.Note($"画面のセットが違う: {Data.ItemName(sel)}");
                    }
                    var held = m.GlamourPrismsHeld;
                    var req = m.GlamourPrismsRequired;
                    ex.Note($"幻影化画面: パーツ {m.Items.Length}枠 / 埋まり {m.SlotsFilled.Count} / プリズム 所持 {held} 必要 {req}");
                    if (held < req) return Fail(ex, $"幻影のプリズムが足りない (所持 {held} / 必要 {req})");
                    ex.Next(5);
                    return false;
                }
                case 5: // 空いている枠にパーツを入れる
                {
                    if (!Game.SetConvertAddon(out var m)) return Fail(ex, "幻影化の画面が閉じた");
                    var empty = m.FirstUnfilledSlot;
                    if (empty == null) { ex.Next(6); return false; }
                    if (ex.InPhase.TotalSeconds > 15) return Fail(ex, $"パーツを入れられない (枠 {empty})");
                    if (!ex.Throttle(500)) return false;
                    m.TryHandOver(empty.Value);
                    return false;
                }
                case 6: // 「幻影化する」→ 確認画面 (ドレッサーに収納をON) →「はい」。反応が無ければ押し直す
                {
                    if (Scanner.FindInBags(s.Pieces[Slots.First()].ItemId) == null) { ex.Next(7); return false; }
                    if (Game.SetConvertConfirm(out var c))
                    {
                        if (!ex.Throttle(Plugin.C.ActionDelayMs)) return false;
                        var cb = c.StoreAsOutfitGlamourCheckBox;
                        if (cb != null && cb->IsEnabled && !cb->IsChecked && checkTries < 3)
                        {
                            checkTries++;
                            cb->SetChecked(true);
                            cb->ClickCheckBox(c.Base);
                            cb->SetChecked(true);
                            ex.Note($"確認画面: チェックボックスをON ({checkTries}回目) → {(cb->IsChecked ? "ON" : "OFF")}");
                            return false;
                        }
                        var yes = c.YesButton;
                        c.Yes();
                        yesClicks++;
                        ex.Note($"確認画面: はい ({yesClicks}回目, チェック {(cb != null && cb->IsChecked ? "ON" : "OFF")}, ボタン {(yes != null && yes->IsEnabled ? "有効" : "無効")})");
                        return false;
                    }
                    if (ex.InPhase.TotalSeconds > 25) return Fail(ex, "幻影化が完了しない");
                    if (Game.SetConvertAddon(out var m))
                    {
                        if (!ex.Throttle(1500)) return false;
                        m.StoreAsGlamour();
                        return false;
                    }
                    // どちらの画面も無い = 処理中。少し待つ
                    if (ex.InPhase.TotalSeconds > 4 && !Game.SetConvertAddon(out _)) ex.Next(7);
                    return false;
                }
                case 10: // HQ が残っていたら失敗 (品質を下げるのは LowerQualityJob で事前に行う)
                {
                    var hq = Slots.Select(i => Scanner.FindInBags(s.Pieces[i].ItemId)).FirstOrDefault(l => l != null && l.Hq);
                    if (hq != null) return Fail(ex, $"{Data.ItemName(hq.ItemId)} が HQ のまま (品質を下げられなかった)");
                    ex.Next(2);
                    return false;
                }
                case 7: // 反映待ち: パーツが鞄から消えたら完了
                {
                    if (Game.SetConvertConfirm(out _) || Game.SetConvertAddon(out _)) { if (ex.InPhase.TotalSeconds > 2) ex.Next(6); return false; }
                    var left = Slots.Count(i => Scanner.FindInBags(s.Pieces[i].ItemId) != null);
                    if (left == 0)
                    {
                        if (Game.SetConvertAddon(out var m)) m.Close();
                        if (Scanner.FindInBags(s.SetId) != null)
                        {
                            ex.Finish(true, "幻影化しました (鞄に出たのでドレッサーへ入れます)");
                            ex.EnqueueReturn(s.SetId);
                        }
                        else ex.Finish(true, Scanner.FindDresserIndex(s.SetId) >= 0 ? "幻影化してドレッサーに収納しました" : "幻影化しました");
                        s.Result = "完了";
                        return true;
                    }
                    if (ex.InPhase.TotalSeconds > 10)
                    {
                        if (Game.SetConvertAddon(out var m)) m.Close();
                        return Fail(ex, $"幻影化が反映されない (鞄に {left}個残り)");
                    }
                    return false;
                }
            }
            return true;
        }
    }

    /// HQ のセットパーツを取り出し → ドレッサーを閉じる → 品質を下げる → ドレッサーを開き直す
    /// (ドレッサーを開いている間は「イベント中」扱いで品質を下げられないため)
    class LowerQualityJob(List<uint> items) : Job
    {
        int idx;
        bool restoreRequested;
        int done, failed;
        public override string Label => $"HQパーツの品質を下げる ({items.Count}個)";
        public override bool NeedsDresser => ex_phase == 0;
        int ex_phase;

        public override bool Step(Executor ex)
        {
            ex_phase = ex.phase;
            switch (ex.phase)
            {
                case 0: // HQ パーツを全部鞄へ
                {
                    if (!Game.DresserWindowOpen) { ex.Status = "ミラージュドレッサーのウィンドウを開いてください"; return false; }
                    while (idx < items.Count && Scanner.FindInBags(items[idx]) != null) { idx++; restoreRequested = false; ex.restoreTries = 0; ex.phaseSince = DateTime.UtcNow; }
                    if (idx >= items.Count) { ex.Next(1); return false; }
                    if (ex.RestoreFromDresser(items[idx], ref restoreRequested, out var err)) return false;
                    if (err != null) { ex.Note($"{Data.ItemName(items[idx])}: {err}"); idx++; restoreRequested = false; ex.restoreTries = 0; return false; }
                    if (ex.InPhase.TotalSeconds > 20) { ex.Note($"{Data.ItemName(items[idx])}: 取り出し待ちタイムアウト"); idx++; restoreRequested = false; ex.phaseSince = DateTime.UtcNow; }
                    return false;
                }
                case 1: // ドレッサーを閉じてイベント状態を抜ける
                {
                    if (Game.DresserWindowOpen || Game.InEvent)
                    {
                        if (ex.Throttle(1500)) Game.CloseDresser();
                        if (ex.InPhase.TotalSeconds > 15) { ex.Status = "ドレッサーを閉じてください"; }
                        return false;
                    }
                    ex.Next(2);
                    return false;
                }
                case 2: // 1個ずつ品質を下げる
                {
                    if (Game.TryClickYes(out var t)) { if (t != null) ex.Note($"確認: {t}"); return false; }
                    var hq = items.Select(Scanner.FindInBags).FirstOrDefault(l => l != null && l.Hq);
                    if (hq == null) { ex.Next(3); return false; }
                    if (Game.TryGetContextMenu(out _))
                    {
                        if (!ex.Throttle(300)) return false;
                        if (!Game.SelectContextEntry(out var all, "品質を下げる", "Lower Quality"))
                        {
                            Game.CloseContextMenu();
                            ex.Note($"{Data.ItemName(hq.ItemId)}: 「品質を下げる」が無い [{all}]");
                            items.Remove(hq.ItemId);
                            failed++;
                        }
                        return false;
                    }
                    if (ex.InPhase.TotalSeconds > 20 + 8 * items.Count) { ex.Note("品質を下げる処理がタイムアウト"); ex.Next(3); return false; }
                    if (!ex.Throttle(1500)) return false;
                    if (!Game.OpenContextForSlot(hq)) Game.EnsureInventoryOpen(hq.Source);
                    return false;
                }
                case 3: // ドレッサーを開き直す
                {
                    if (Game.DresserWindowOpen && Scanner.DresserLoaded)
                    {
                        done = items.Count(id => { var l = Scanner.FindInBags(id); return l != null && !l.Hq; });
                        ex.Finish(failed == 0, $"NQ にしました {done}個" + (failed > 0 ? $" / 失敗 {failed}個" : ""));
                        return true;
                    }
                    if (ex.Throttle(3000) && !Game.InEvent && !Game.OpenDresser()) ex.Status = "近くのミラージュドレッサーを開いてください";
                    return false;
                }
            }
            return true;
        }
    }

    /// 鞄/アーマリーのアイテムをドレッサーへ収納 (コンテキストメニュー経由)
    class ReturnJob(uint itemId, ReturnCandidate cand) : Job
    {
        public uint ItemId => itemId;
        int tries;
        public override string Label => $"ドレッサー ← {Data.ItemName(itemId)}";

        bool Result(Executor ex, bool ok, string msg)
        {
            Game.CloseContextMenu();
            ex.Finish(ok, msg);
            if (cand != null) cand.Result = ok ? "完了" : "失敗";
            return true;
        }

        public override bool Step(Executor ex)
        {
            switch (ex.phase)
            {
                case 0: // コンテキストメニューを開く
                {
                    if (!Game.DresserWindowOpen) { ex.Status = "ミラージュドレッサーのウィンドウを開いてください"; return false; }
                    var loc = Scanner.FindInBags(itemId);
                    if (loc == null) return Result(ex, true, "鞄に無い (収納済み)");
                    if (!ex.Throttle(Plugin.C.ActionDelayMs)) return false;
                    if (!Game.OpenContextForSlot(loc, ex.InPhase.TotalSeconds > 4))
                    {
                        Game.EnsureInventoryOpen(loc.Source);
                        ex.Status = loc.Source == Source.Armory ? "アーマリーチェストを開いてください" : "所持品ウィンドウを開いてください";
                        if (ex.InPhase.TotalSeconds > 10) return Result(ex, false, ex.Status + " (" + Game.InventoryAddonsDebug() + ")");
                        return false;
                    }
                    ex.Next(1);
                    return false;
                }
                case 1: // 「ミラージュドレッサーに収納」系を選ぶ
                {
                    if (!Game.TryGetContextMenu(out _))
                    {
                        if (ex.InPhase.TotalSeconds > 3) { if (++tries > 2) return Result(ex, false, "メニューが開かない"); ex.Next(0); }
                        return false;
                    }
                    if (!ex.Throttle(300)) return false;
                    if (!Game.SelectContextEntry(out var entries, "ドレッサー", "Glamour Dresser")) return Result(ex, false, $"収納の項目が無い [{entries}]");
                    ex.Next(2);
                    return false;
                }
                case 2: // 確認ダイアログが出たら はい / 鞄から消えたら完了
                {
                    if (Game.TryClickYes(out var text)) { ex.Note($"確認: {text}"); return false; }
                    if (Scanner.FindInBags(itemId) == null) return Result(ex, true, "収納しました");
                    if (ex.InPhase.TotalSeconds > 8) return Result(ex, false, "収納の反映待ちタイムアウト");
                    return false;
                }
            }
            return true;
        }
    }
}
