using Lumina.Excel.Sheets;
using System.Collections.Generic;
using System.Linq;

namespace DresserTidy;

/// ゲームデータ (Cabinet / MirageStoreSetItem) の索引
public static class Data
{
    /// MirageStoreSetItem の列数 (MainHand..Ring)
    public const int SetSlots = 11;
    public static readonly string[] SlotNames = ["武器", "副装備", "頭", "胴", "手", "脚", "足", "耳", "首", "腕", "指"];

    /// itemId -> Cabinet RowId
    public static Dictionary<uint, uint> CabinetByItem { get; private set; } = [];
    /// setItemId -> 各スロットの itemId (0 = なし)
    public static Dictionary<uint, uint[]> SetPieces { get; private set; } = [];
    /// pieceItemId -> 含まれるセット
    public static Dictionary<uint, List<uint>> SetsByPiece { get; private set; } = [];

    public static void Load()
    {
        CabinetByItem = Svc.Data.GetExcelSheet<Cabinet>()
            .Where(x => x.Item.RowId != 0)
            .GroupBy(x => x.Item.RowId)
            .ToDictionary(g => g.Key, g => g.First().RowId);

        var sets = new Dictionary<uint, uint[]>();
        var byPiece = new Dictionary<uint, List<uint>>();
        foreach (var row in Svc.Data.GetExcelSheet<MirageStoreSetItem>())
        {
            uint[] p =
            [
                row.MainHand.RowId, row.OffHand.RowId, row.Head.RowId, row.Body.RowId, row.Hands.RowId,
                row.Legs.RowId, row.Feet.RowId, row.Earrings.RowId, row.Necklace.RowId, row.Bracelets.RowId, row.Ring.RowId,
            ];
            if (p.All(x => x == 0)) continue;
            sets[row.RowId] = p;
            foreach (var id in p.Where(x => x != 0))
            {
                if (!byPiece.TryGetValue(id, out var l)) byPiece[id] = l = [];
                l.Add(row.RowId);
            }
        }
        SetPieces = sets;
        SetsByPiece = byPiece;
    }

    public static string ItemName(uint id) =>
        Svc.Data.GetExcelSheet<Item>().TryGetRow(id, out var r) ? r.Name.ToString() : $"#{id}";

    public static ushort ItemIcon(uint id) =>
        Svc.Data.GetExcelSheet<Item>().TryGetRow(id, out var r) ? r.Icon : (ushort)0;
}
