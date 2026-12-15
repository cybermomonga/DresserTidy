using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.UI;
using FFXIVClientStructs.FFXIV.Client.UI.Misc;
using System.Collections.Generic;
using System.Linq;

namespace DresserTidy;

public enum Source { Dresser, Bag, Armory }

/// アイテム1個の所在
public class Loc
{
    public uint ItemId;          // 基本ID (HQフラグなし)
    public Source Source;
    public int DresserIndex = -1;
    public InventoryType Type;
    public int Slot;
    public bool Dyed, Materia, Glamoured, InGearset;
    public bool Hq;

    public string Where => Source switch
    {
        Source.Dresser => "ドレッサー",
        Source.Bag => "鞄",
        _ => "アーマリー",
    };

    public List<string> Warnings()
    {
        var w = new List<string>();
        if (Dyed) w.Add("染色あり");
        if (Materia) w.Add("マテリア装着");
        if (Glamoured) w.Add("投影済み");
        if (InGearset) w.Add("ギアセット使用中");
        return w;
    }
    public bool Risky => Dyed || Materia || Glamoured || InGearset;
}

public class CabinetCandidate
{
    public Loc Loc;
    public uint CabinetId;
    public string Name;
    public bool Selected;
    public string Result = "";
}

public class SetCandidate
{
    public uint SetId;
    public string Name;
    /// 既存のセットに追加する場合のドレッサー位置 (-1 = 新規)
    public int ExistingIndex = -1;
    /// スロット順 (0..10)。null = このスロットは対象外(なし/既に登録済み)
    public Loc[] Pieces = new Loc[Data.SetSlots];
    public int PieceCount => Pieces.Count(x => x != null);
    public bool Selected;
    public bool Risky => Pieces.Any(p => p != null && p.Risky);
    public string Result = "";
}

/// 鞄/アーマリーにある、キャビネットにもセットにもならないセットパーツ → ドレッサーへ
public class ReturnCandidate
{
    public Loc Loc;
    public string Name;
    public bool Selected;
    public string Result = "";
}

public static unsafe class Scanner
{
    public const uint HqOffset = 1_000_000;

    public static readonly InventoryType[] BagTypes =
        [InventoryType.Inventory1, InventoryType.Inventory2, InventoryType.Inventory3, InventoryType.Inventory4];

    public static readonly InventoryType[] ArmoryTypes =
    [
        InventoryType.ArmoryMainHand, InventoryType.ArmoryOffHand, InventoryType.ArmoryHead, InventoryType.ArmoryBody,
        InventoryType.ArmoryHands, InventoryType.ArmoryLegs, InventoryType.ArmoryFeets,
        InventoryType.ArmoryEar, InventoryType.ArmoryNeck, InventoryType.ArmoryWrist, InventoryType.ArmoryRings,
    ];

    public static bool DresserLoaded => MirageManager.Instance() != null && MirageManager.Instance()->PrismBoxLoaded;
    public static bool CabinetLoaded => UIState.Instance()->Cabinet.IsCabinetLoaded();

    public static bool InCabinet(uint cabinetId) => UIState.Instance()->Cabinet.IsItemInCabinet(cabinetId);

    /// ドレッサーの中身 (index, rawId)
    public static List<(int index, uint raw)> DresserEntries()
    {
        var ret = new List<(int, uint)>();
        var mm = MirageManager.Instance();
        if (mm == null) return ret;
        for (var i = 0; i < 800; i++)
        {
            var raw = mm->PrismBoxItemIds[i];
            if (raw != 0) ret.Add((i, raw));
        }
        return ret;
    }

    public static int FindDresserIndex(uint baseId)
    {
        foreach (var (i, raw) in DresserEntries())
            if (raw % HqOffset == baseId) return i;
        return -1;
    }

    static HashSet<uint> GearsetItemIds()
    {
        var ret = new HashSet<uint>();
        var gm = RaptureGearsetModule.Instance();
        if (gm == null) return ret;
        for (var i = 0; i < 100; i++)
        {
            if (!gm->IsValidGearset(i)) continue;
            var e = gm->GetGearset(i);
            if (e == null) continue;
            foreach (var it in e->Items)
                if (it.ItemId != 0) ret.Add(it.ItemId % HqOffset);
        }
        return ret;
    }

    /// 鞄+アーマリーにあるアイテム
    public static List<Loc> BagItems()
    {
        var ret = new List<Loc>();
        var gear = GearsetItemIds();
        var im = InventoryManager.Instance();
        foreach (var type in BagTypes.Concat(ArmoryTypes))
        {
            var c = im->GetInventoryContainer(type);
            if (c == null) continue;
            for (var i = 0; i < c->Size; i++)
            {
                var s = c->GetInventorySlot(i);
                if (s == null) continue;
                var id = s->GetBaseItemId();
                if (id == 0) continue;
                ret.Add(new Loc
                {
                    ItemId = id,
                    Source = BagTypes.Contains(type) ? Source.Bag : Source.Armory,
                    Type = type,
                    Slot = i,
                    Dyed = s->GetStain(0) != 0 || s->GetStain(1) != 0,
                    Materia = s->GetMateriaCount() > 0,
                    Glamoured = s->GetGlamourId() != 0,
                    InGearset = gear.Contains(id),
                    Hq = s->IsHighQuality(),
                });
            }
        }
        return ret;
    }

    /// 取り出しを弾かれた理由の手がかり
    public static string DiagnoseRestore(uint itemId)
    {
        var why = new List<string>();
        if (Svc.Data.GetExcelSheet<Lumina.Excel.Sheets.Item>().TryGetRow(itemId, out var row) && row.IsUnique) why.Add("ユニーク");
        var im = InventoryManager.Instance();
        foreach (var t in new[] { InventoryType.EquippedItems })
        {
            var c = im->GetInventoryContainer(t);
            if (c == null) continue;
            for (var i = 0; i < c->Size; i++)
            {
                var it = c->GetInventorySlot(i);
                if (it == null) continue;
                if (it->GetBaseItemId() == itemId) why.Add("装備中");
                if (it->GetGlamourId() == itemId) why.Add("装備に投影中");
            }
        }
        var mm = MirageManager.Instance();
        if (mm->GlamourPlatesLoaded)
        {
            for (var p = 0; p < 20; p++)
                foreach (var id in mm->GlamourPlates[p].ItemIds)
                    if (id % HqOffset == itemId) { why.Add($"プレート{p + 1}に登録"); break; }
        }
        var full = ArmoryTypes.Where(t =>
        {
            var c = im->GetInventoryContainer(t);
            if (c == null) return false;
            for (var i = 0; i < c->Size; i++) if (c->GetInventorySlot(i)->GetBaseItemId() == 0) return false;
            return true;
        }).Select(t => t.ToString().Replace("Armory", "")).ToList();
        if (full.Count > 0) why.Add("満杯のアーマリー: " + string.Join(",", full));
        why.Add($"鞄の空き {FreeBagSlots()}");
        return string.Join(" / ", why);
    }

    public static Loc FindInBags(uint baseId) => BagItems().FirstOrDefault(x => x.ItemId == baseId);

    public static int FreeBagSlots()
    {
        var n = 0;
        var im = InventoryManager.Instance();
        foreach (var t in BagTypes)
        {
            var c = im->GetInventoryContainer(t);
            if (c == null) continue;
            for (var i = 0; i < c->Size; i++)
                if (c->GetInventorySlot(i)->GetBaseItemId() == 0) n++;
        }
        return n;
    }

    public class Result
    {
        public List<CabinetCandidate> Cabinet = [];
        public List<SetCandidate> Sets = [];
        public List<ReturnCandidate> Returns = [];
        public int AlreadyInCabinet;
        public int DresserUsed;
    }

    public static Result Scan()
    {
        var r = new Result();
        var mm = MirageManager.Instance();

        // ---- 全アイテムの所在 ----
        var all = new List<Loc>();
        var existingSets = new Dictionary<uint, int>(); // setId -> dresser index
        foreach (var (i, raw) in DresserEntries())
        {
            r.DresserUsed++;
            var id = raw % HqOffset;
            if (Data.SetPieces.ContainsKey(id)) { existingSets[id] = i; continue; }
            all.Add(new Loc
            {
                ItemId = id,
                Source = Source.Dresser,
                DresserIndex = i,
                Dyed = mm->PrismBoxStain0Ids[i] != 0 || mm->PrismBoxStain1Ids[i] != 0,
                Hq = raw >= HqOffset,
            });
        }
        all.AddRange(BagItems());

        // ---- キャビネット優先 ----
        var cabinetIds = new HashSet<uint>();
        foreach (var loc in all)
        {
            if (!Data.CabinetByItem.TryGetValue(loc.ItemId, out var cab)) continue;
            if (InCabinet(cab)) { r.AlreadyInCabinet++; continue; } // 既に入っている(重複)
            if (!cabinetIds.Add(loc.ItemId)) continue;             // 同じものは1個だけ
            r.Cabinet.Add(new CabinetCandidate
            {
                Loc = loc,
                CabinetId = cab,
                Name = Data.ItemName(loc.ItemId),
                Selected = !loc.Risky,
            });
        }

        // ---- セット化 (キャビネット行きのものは除外) ----
        var pool = all.Where(x => !Data.CabinetByItem.ContainsKey(x.ItemId) && Data.SetsByPiece.ContainsKey(x.ItemId))
                      .GroupBy(x => x.ItemId)
                      .ToDictionary(g => g.Key, g => g.OrderBy(l => l.Risky).ThenBy(l => l.Source).ToList());
        var claimed = new HashSet<uint>();

        // 既存セットへの追加を先に
        foreach (var (setId, idx) in existingSets)
        {
            var pieces = Data.SetPieces[setId];
            var c = new SetCandidate { SetId = setId, Name = Data.ItemName(setId), ExistingIndex = idx };
            for (var s = 0; s < Data.SetSlots; s++)
            {
                var pid = pieces[s];
                if (pid == 0 || claimed.Contains(pid)) continue;
                if (mm->IsSetSlotUnlocked((uint)idx, s)) continue;
                if (pool.TryGetValue(pid, out var locs)) c.Pieces[s] = locs[0];
            }
            if (c.PieceCount == 0) continue;
            foreach (var p in c.Pieces) if (p != null) claimed.Add(p.ItemId);
            c.Selected = !c.Risky;
            r.Sets.Add(c);
        }

        // 新規セット (全パーツが揃っているもののみ)
        foreach (var (setId, pieces) in Data.SetPieces)
        {
            if (existingSets.ContainsKey(setId)) continue;
            var c = new SetCandidate { SetId = setId, Name = Data.ItemName(setId) };
            var ok = true;
            for (var s = 0; s < Data.SetSlots && ok; s++)
            {
                var pid = pieces[s];
                if (pid == 0) continue;
                if (claimed.Contains(pid) || !pool.TryGetValue(pid, out var locs)) { ok = false; break; }
                c.Pieces[s] = locs[0];
            }
            if (!ok || c.PieceCount == 0) continue;
            foreach (var p in c.Pieces) if (p != null) claimed.Add(p.ItemId);
            c.Selected = !c.Risky;
            r.Sets.Add(c);
        }

        // ---- 余ったセットパーツ (鞄/アーマリー) はドレッサーへ ----
        var returned = new HashSet<uint>();
        foreach (var loc in all)
        {
            if (loc.Source == Source.Dresser) continue;
            if (Data.CabinetByItem.ContainsKey(loc.ItemId)) continue;
            if (!Data.SetsByPiece.ContainsKey(loc.ItemId)) continue;
            if (claimed.Contains(loc.ItemId) || !returned.Add(loc.ItemId)) continue;
            r.Returns.Add(new ReturnCandidate { Loc = loc, Name = Data.ItemName(loc.ItemId), Selected = !loc.Risky });
        }
        r.Returns = r.Returns.OrderBy(x => x.Name).ToList();

        r.Cabinet = r.Cabinet.OrderBy(x => x.Loc.Source).ThenBy(x => x.Name).ToList();
        r.Sets = r.Sets.OrderBy(x => x.ExistingIndex < 0).ThenBy(x => x.Name).ToList();
        return r;
    }
}
