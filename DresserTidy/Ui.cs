using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using System;
using System.Numerics;

namespace DresserTidy;

/// 見た目のための小さな部品集 (ダーク + シーグリーンのアクセント)
public static class Ui
{
    // ---- palette ----
    public static readonly Vector4 Bg = Hex(0x14171C);
    public static readonly Vector4 Surface = Hex(0x1C2129);
    public static readonly Vector4 SurfaceHi = Hex(0x252B35);
    public static readonly Vector4 Border = Hex(0x2E3540);
    public static readonly Vector4 Text = Hex(0xE6EAF0);
    public static readonly Vector4 Muted = Hex(0x8B95A5);
    public static readonly Vector4 Accent = Hex(0x2DD4BF);
    public static readonly Vector4 AccentDim = Hex(0x14B8A6, 0.22f);
    public static readonly Vector4 Danger = Hex(0xF87171);
    public static readonly Vector4 Warn = Hex(0xFBBF24);
    public static readonly Vector4 Ok = Hex(0x4ADE80);
    public static readonly Vector4 Info = Hex(0x60A5FA);

    public static Vector4 Hex(uint rgb, float a = 1f) =>
        new(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, a);
    public static Vector4 WithAlpha(this Vector4 c, float a) => new(c.X, c.Y, c.Z, a);
    static uint U32(Vector4 c) => ImGui.GetColorU32(c);

    const int ColorCount = 20;
    const int VarCount = 10;

    public static void PushTheme()
    {
        ImGui.PushStyleColor(ImGuiCol.WindowBg, Bg);
        ImGui.PushStyleColor(ImGuiCol.TitleBg, Bg);
        ImGui.PushStyleColor(ImGuiCol.TitleBgActive, Bg);
        ImGui.PushStyleColor(ImGuiCol.TitleBgCollapsed, Bg);
        ImGui.PushStyleColor(ImGuiCol.Border, Border);
        ImGui.PushStyleColor(ImGuiCol.Text, Text);
        ImGui.PushStyleColor(ImGuiCol.TextDisabled, Muted);
        ImGui.PushStyleColor(ImGuiCol.FrameBg, SurfaceHi);
        ImGui.PushStyleColor(ImGuiCol.FrameBgHovered, SurfaceHi.WithAlpha(0.8f) + new Vector4(0.05f, 0.05f, 0.05f, 0));
        ImGui.PushStyleColor(ImGuiCol.FrameBgActive, SurfaceHi);
        ImGui.PushStyleColor(ImGuiCol.Button, SurfaceHi);
        ImGui.PushStyleColor(ImGuiCol.ButtonHovered, Hex(0x313947));
        ImGui.PushStyleColor(ImGuiCol.ButtonActive, Hex(0x3A4352));
        ImGui.PushStyleColor(ImGuiCol.CheckMark, Accent);
        ImGui.PushStyleColor(ImGuiCol.SliderGrab, Accent);
        ImGui.PushStyleColor(ImGuiCol.SliderGrabActive, Accent);
        ImGui.PushStyleColor(ImGuiCol.PlotHistogram, Accent);
        ImGui.PushStyleColor(ImGuiCol.Header, AccentDim);
        ImGui.PushStyleColor(ImGuiCol.HeaderHovered, AccentDim.WithAlpha(0.35f));
        ImGui.PushStyleColor(ImGuiCol.Separator, Border);

        ImGui.PushStyleVar(ImGuiStyleVar.WindowRounding, 12f);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(16, 14));
        ImGui.PushStyleVar(ImGuiStyleVar.FrameRounding, 8f);
        ImGui.PushStyleVar(ImGuiStyleVar.FramePadding, new Vector2(10, 6));
        ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, new Vector2(8, 8));
        ImGui.PushStyleVar(ImGuiStyleVar.GrabRounding, 8f);
        ImGui.PushStyleVar(ImGuiStyleVar.ChildRounding, 10f);
        ImGui.PushStyleVar(ImGuiStyleVar.PopupRounding, 8f);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowBorderSize, 1f);
        ImGui.PushStyleVar(ImGuiStyleVar.FrameBorderSize, 0f);
    }

    public static void PopTheme()
    {
        ImGui.PopStyleVar(VarCount);
        ImGui.PopStyleColor(ColorCount);
    }

    // ---- text ----
    public static void Icon(FontAwesomeIcon icon, Vector4? color = null)
    {
        ImGui.PushFont(UiBuilder.IconFont);
        if (color.HasValue) ImGui.TextColored(color.Value, icon.ToIconString());
        else ImGui.TextUnformatted(icon.ToIconString());
        ImGui.PopFont();
    }

    public static void TextMuted(string s) => ImGui.TextColored(Muted, s);

    public static void Title(string s, float scale = 1.35f)
    {
        ImGui.SetWindowFontScale(scale);
        ImGui.TextUnformatted(s);
        ImGui.SetWindowFontScale(1f);
    }

    public static void SectionLabel(string s)
    {
        ImGui.SetWindowFontScale(0.85f);
        ImGui.TextColored(Muted, s.ToUpperInvariant());
        ImGui.SetWindowFontScale(1f);
    }

    // ---- pill / badge ----
    public static void Pill(string text, Vector4 color, bool dot = true)
    {
        var dl = ImGui.GetWindowDrawList();
        var pad = new Vector2(10, 3);
        var ts = ImGui.CalcTextSize(text);
        var dotW = dot ? 12f : 0f;
        var size = new Vector2(ts.X + pad.X * 2 + dotW, ts.Y + pad.Y * 2);
        var p = ImGui.GetCursorScreenPos();
        dl.AddRectFilled(p, p + size, U32(color.WithAlpha(0.16f)), size.Y / 2);
        dl.AddRect(p, p + size, U32(color.WithAlpha(0.45f)), size.Y / 2);
        if (dot)
            dl.AddCircleFilled(p + new Vector2(pad.X + 3, size.Y / 2), 3.5f, U32(color));
        dl.AddText(p + new Vector2(pad.X + dotW, pad.Y), U32(color), text);
        ImGui.Dummy(size);
    }

    /// 右寄せでピルを描く
    public static void PillRight(string text, Vector4 color)
    {
        var w = ImGui.CalcTextSize(text).X + 20 + 12;
        ImGui.SameLine(ImGui.GetContentRegionMax().X - w);
        Pill(text, color);
    }

    // ---- card ----
    static readonly System.Collections.Generic.Dictionary<string, float> cardHeights = [];

    /// 角丸カード。子ウィンドウの高さは前フレームで測った中身の高さを使う
    public static void Card(string id, Action body, Vector4? accentEdge = null)
    {
        var key = $"card_{id}";
        var h = cardHeights.TryGetValue(key, out var hh) ? hh : 60f;
        ImGui.PushStyleColor(ImGuiCol.ChildBg, Surface);
        ImGui.PushStyleColor(ImGuiCol.Border, Border);
        ImGui.PushStyleVar(ImGuiStyleVar.ChildRounding, 10f);
        ImGui.PushStyleVar(ImGuiStyleVar.ChildBorderSize, 1f);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(14, 12));
        ImGui.BeginChild(key, new Vector2(ImGui.GetContentRegionAvail().X, h), true,
            ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse | ImGuiWindowFlags.AlwaysUseWindowPadding);
        ImGui.PopStyleVar(3);
        ImGui.PopStyleColor(2);
        if (accentEdge.HasValue)
        {
            var p = ImGui.GetWindowPos();
            var sz = ImGui.GetWindowSize();
            ImGui.GetWindowDrawList().AddRectFilled(p, new Vector2(p.X + 3, p.Y + sz.Y), U32(accentEdge.Value), 10f, ImDrawFlags.RoundCornersLeft);
        }
        body();
        // 中身の高さ + 下パディング (ItemSpacing ぶんを引く)
        var contentH = ImGui.GetCursorPosY() - ImGui.GetStyle().ItemSpacing.Y + 12f;
        cardHeights[key] = MathF.Ceiling(contentH);
        ImGui.EndChild();
        ImGui.Dummy(new Vector2(0, 2));
    }

    // ---- buttons ----
    public static bool PrimaryButton(string label, FontAwesomeIcon icon, Vector4 color, float width = -1, float height = 36)
    {
        if (width < 0) width = ImGui.GetContentRegionAvail().X;
        ImGui.PushStyleColor(ImGuiCol.Button, color.WithAlpha(0.85f));
        ImGui.PushStyleColor(ImGuiCol.ButtonHovered, color);
        ImGui.PushStyleColor(ImGuiCol.ButtonActive, color.WithAlpha(0.7f));
        ImGui.PushStyleColor(ImGuiCol.Text, Hex(0x0B1015));
        var p = ImGui.GetCursorScreenPos();
        var clicked = ImGui.Button($"##{label}", new Vector2(width, height));
        // アイコン + テキストを中央に
        ImGui.PushFont(UiBuilder.IconFont);
        var iconStr = icon.ToIconString();
        var iconSize = ImGui.CalcTextSize(iconStr);
        ImGui.PopFont();
        var textSize = ImGui.CalcTextSize(label);
        var total = iconSize.X + 8 + textSize.X;
        var x = p.X + (width - total) / 2;
        var dl = ImGui.GetWindowDrawList();
        var col = U32(Hex(0x0B1015));
        ImGui.PushFont(UiBuilder.IconFont);
        dl.AddText(new Vector2(x, p.Y + (height - iconSize.Y) / 2), col, iconStr);
        ImGui.PopFont();
        dl.AddText(new Vector2(x + iconSize.X + 8, p.Y + (height - textSize.Y) / 2), col, label);
        ImGui.PopStyleColor(4);
        return clicked;
    }

    public static bool IconButton(string id, FontAwesomeIcon icon, string tooltip = null, Vector4? color = null)
    {
        ImGui.PushStyleColor(ImGuiCol.Button, Vector4.Zero);
        ImGui.PushStyleColor(ImGuiCol.ButtonHovered, SurfaceHi);
        ImGui.PushStyleVar(ImGuiStyleVar.FramePadding, new Vector2(6, 4));
        ImGui.PushFont(UiBuilder.IconFont);
        if (color.HasValue) ImGui.PushStyleColor(ImGuiCol.Text, color.Value);
        var r = ImGui.Button($"{icon.ToIconString()}##{id}");
        if (color.HasValue) ImGui.PopStyleColor();
        ImGui.PopFont();
        ImGui.PopStyleVar();
        ImGui.PopStyleColor(2);
        if (tooltip != null && ImGui.IsItemHovered()) ImGui.SetTooltip(tooltip);
        return r;
    }

    public static bool GhostButton(string label)
    {
        ImGui.PushStyleColor(ImGuiCol.Button, Vector4.Zero);
        ImGui.PushStyleColor(ImGuiCol.ButtonHovered, SurfaceHi);
        ImGui.PushStyleColor(ImGuiCol.Text, Muted);
        ImGui.PushStyleVar(ImGuiStyleVar.FramePadding, new Vector2(8, 3));
        var r = ImGui.Button(label);
        ImGui.PopStyleVar();
        ImGui.PopStyleColor(3);
        return r;
    }

    // ---- toggle switch ----
    public static bool Toggle(string id, ref bool v)
    {
        var p = ImGui.GetCursorScreenPos();
        var h = ImGui.GetFrameHeight() * 0.72f;
        var w = h * 1.8f;
        var yOff = (ImGui.GetFrameHeight() - h) / 2;
        p.Y += yOff;
        ImGui.SetCursorScreenPos(p);
        var clicked = ImGui.InvisibleButton(id, new Vector2(w, h));
        if (clicked) v = !v;
        var dl = ImGui.GetWindowDrawList();
        var bg = v ? Accent : (ImGui.IsItemHovered() ? Hex(0x3A4352) : Hex(0x343B47));
        dl.AddRectFilled(p, p + new Vector2(w, h), U32(bg), h / 2);
        var r = h / 2 - 2.5f;
        var cx = v ? p.X + w - h / 2 : p.X + h / 2;
        dl.AddCircleFilled(new Vector2(cx, p.Y + h / 2), r, U32(Hex(0xFFFFFF)));
        return clicked;
    }

    // ---- stat ----
    public static void Stat(string label, string value, Vector4? color = null)
    {
        ImGui.BeginGroup();
        ImGui.SetWindowFontScale(0.85f);
        ImGui.TextColored(Muted, label);
        ImGui.SetWindowFontScale(1.25f);
        ImGui.TextColored(color ?? Text, value);
        ImGui.SetWindowFontScale(1f);
        ImGui.EndGroup();
    }

    /// 横並びの統計 (等間隔)
    public static void Stats(params (string label, string value, Vector4? color)[] items)
    {
        var w = ImGui.GetContentRegionAvail().X / items.Length;
        var x0 = ImGui.GetCursorPosX();
        for (var i = 0; i < items.Length; i++)
        {
            if (i > 0) ImGui.SameLine(x0 + w * i);
            Stat(items[i].label, items[i].value, items[i].color);
        }
    }

    // ---- progress ----
    public static void Progress(float frac, string overlay = "", float height = 8)
    {
        var dl = ImGui.GetWindowDrawList();
        var p = ImGui.GetCursorScreenPos();
        var w = ImGui.GetContentRegionAvail().X;
        frac = Math.Clamp(frac, 0, 1);
        dl.AddRectFilled(p, p + new Vector2(w, height), U32(SurfaceHi), height / 2);
        if (frac > 0)
            dl.AddRectFilled(p, p + new Vector2(Math.Max(height, w * frac), height), U32(Accent), height / 2);
        ImGui.Dummy(new Vector2(w, height));
        if (!string.IsNullOrEmpty(overlay))
        {
            ImGui.SetWindowFontScale(0.85f);
            ImGui.TextColored(Muted, overlay);
            ImGui.SetWindowFontScale(1f);
        }
    }

    // ---- segmented tabs ----
    public static int Segmented(string id, int current, params (FontAwesomeIcon icon, string label)[] items)
    {
        var dl = ImGui.GetWindowDrawList();
        var p = ImGui.GetCursorScreenPos();
        var w = ImGui.GetContentRegionAvail().X;
        var h = 34f;
        dl.AddRectFilled(p, p + new Vector2(w, h), U32(Surface), 10f);
        dl.AddRect(p, p + new Vector2(w, h), U32(Border), 10f);
        var seg = (w - 6) / items.Length;
        var result = current;
        for (var i = 0; i < items.Length; i++)
        {
            var sp = p + new Vector2(3 + seg * i, 3);
            var ss = new Vector2(seg, h - 6);
            ImGui.SetCursorScreenPos(sp);
            if (ImGui.InvisibleButton($"{id}{i}", ss)) result = i;
            var hovered = ImGui.IsItemHovered();
            var active = i == current;
            if (active) dl.AddRectFilled(sp, sp + ss, U32(SurfaceHi), 8f);
            else if (hovered) dl.AddRectFilled(sp, sp + ss, U32(SurfaceHi.WithAlpha(0.5f)), 8f);

            var col = U32(active ? Accent : (hovered ? Text : Muted));
            ImGui.PushFont(UiBuilder.IconFont);
            var ic = items[i].icon.ToIconString();
            var icS = ImGui.CalcTextSize(ic);
            ImGui.PopFont();
            var tS = ImGui.CalcTextSize(items[i].label);
            var tot = icS.X + 6 + tS.X;
            var x = sp.X + (ss.X - tot) / 2;
            ImGui.PushFont(UiBuilder.IconFont);
            dl.AddText(new Vector2(x, sp.Y + (ss.Y - icS.Y) / 2), col, ic);
            ImGui.PopFont();
            dl.AddText(new Vector2(x + icS.X + 6, sp.Y + (ss.Y - tS.Y) / 2), active ? U32(Text) : col, items[i].label);
        }
        ImGui.SetCursorScreenPos(p);
        ImGui.Dummy(new Vector2(w, h));
        ImGui.Dummy(new Vector2(0, 2));
        return result;
    }
}
