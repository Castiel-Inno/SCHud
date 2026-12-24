using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Linq;

// Style d'un constructeur (couleurs, forme du cadre, style des barres, police)
class Theme
{
    public string Accent { get; set; } = "#4FD8FF";
    public string Value { get; set; } = "#E6F9FF";
    public string Label { get; set; } = "#8FB4C4";
    public string Panel { get; set; } = "#0A1218";
    public int PanelAlpha { get; set; } = 170;
    public string Frame { get; set; } = "bracket"; // bracket | chamfer | round | line
    public string Bar { get; set; } = "seg";       // seg | smooth
    public string Font { get; set; } = "Bahnschrift SemiCondensed";
}

// Thèmes fournis : points de départ, modifiables dans l'éditeur (layout.json > themes)
static class Defauts
{
    static Theme T(string accent, string value, string label, string panel, string frame, string bar, int alpha = 170) =>
        new Theme { Accent = accent, Value = value, Label = label, Panel = panel, Frame = frame, Bar = bar, PanelAlpha = alpha };

    public static readonly Dictionary<string, Theme> Themes = new()
    {
        ["DEFAULT"] = T("#4FD8FF", "#E6F9FF", "#8FB4C4", "#0A1218", "bracket", "seg"),
        ["RSI"] = T("#5EB8FF", "#FFA64D", "#9DB8CC", "#0B1620", "round", "seg"),
        ["DRAK"] = T("#FFB020", "#FFE2A3", "#B59A6A", "#16100A", "chamfer", "seg", 190),
        ["AEGS"] = T("#7FE3E8", "#F0FEFF", "#7FA9AD", "#08141A", "bracket", "smooth"),
        ["ANVL"] = T("#9BD35A", "#EAFBD2", "#8FA877", "#0E140A", "chamfer", "seg"),
        ["ORIG"] = T("#E8D9A8", "#FFFFFF", "#BFB38F", "#12110E", "line", "smooth", 150),
        ["MISC"] = T("#2FD4B8", "#DFFBF5", "#7DB5AB", "#081512", "round", "smooth"),
        ["CRUS"] = T("#6FA8FF", "#EAF2FF", "#8EA3C4", "#0A1020", "bracket", "seg"),
        ["ARGO"] = T("#FF7A3D", "#FFE0CC", "#B58C75", "#170E09", "chamfer", "seg", 190),
        ["ESPR"] = T("#A7E36B", "#F0FFE0", "#8FAF78", "#0C130A", "round", "smooth"),
        ["CNOU"] = T("#FFC857", "#FFF1CC", "#B8A06A", "#15110A", "chamfer", "seg"),
        ["CRSD"] = T("#6FA8FF", "#EAF2FF", "#8EA3C4", "#0A1020", "bracket", "seg"),
        ["KRIG"] = T("#C9E6F2", "#FFFFFF", "#8FA7B3", "#0B1218", "line", "smooth", 160),
        ["MRAI"] = T("#FF4D7A", "#FFE6EE", "#C48A9C", "#160A10", "chamfer", "smooth", 180),
        ["GREY"] = T("#D9893A", "#FFE3C2", "#A88660", "#17100A", "chamfer", "seg", 200),
        ["AOPA"] = T("#7EE0B0", "#F1E6B0", "#9AB89F", "#0A1612", "round", "smooth", 150),
        ["BANU"] = T("#E0A040", "#FFF0CF", "#B39560", "#16110A", "round", "seg", 180),
        ["GAMA"] = T("#6FD0E8", "#F2EBD6", "#9AAFB6", "#0A141A", "round", "smooth", 160),
        ["VNDU"] = T("#FF3B2F", "#FFD9D5", "#B07570", "#160807", "chamfer", "seg", 200),
        ["GRIN"] = T("#F2C200", "#FFF6C7", "#B3A24D", "#14120A", "chamfer", "seg", 200),
        ["TMBL"] = T("#C9B24A", "#F6EFCB", "#A39A6A", "#12120A", "bracket", "seg", 190),
    };
}

static class Rendu
{
    static readonly Lazy<HashSet<string>> Dispo = new(() => new HashSet<string>(FontFamily.Families.Select(f => f.Name)));
    static readonly string[] Repli = { "Bahnschrift SemiCondensed", "Bahnschrift", "Segoe UI Semibold", "Consolas" };

    static string Police(string voulue)
    {
        if (!string.IsNullOrEmpty(voulue) && Dispo.Value.Contains(voulue)) return voulue;
        foreach (var p in Repli) if (Dispo.Value.Contains(p)) return p;
        return FontFamily.GenericSansSerif.Name;
    }

    public static bool En;

    public static void Preparer(Graphics g)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
    }

    // Texte de la valeur (sans le libellé)
    public static string Valeur(Block b, object v)
    {
        if (v == null) return "—";
        if (v is string s) return s;
        if (v is bool bo) return En ? (bo ? "YES" : "NO") : (bo ? "OUI" : "NON");
        if (v is Enum) return v.ToString();
        if (v is IList l) return string.Join(" ", l.Cast<object>().Select(e => e is float or double ? Num(b, e) : e?.ToString()));
        if (v is IConvertible) return Num(b, v);
        return v.ToString();
    }

    static string Num(Block b, object v) => (Convert.ToDouble(v) * b.Mul).ToString("F" + b.Decimals) + b.Unit;

    static Color Hex(string s, int a = 255)
    {
        a = Math.Clamp(a, 0, 255);
        try { return Color.FromArgb(a, ColorTranslator.FromHtml(s)); }
        catch { return Color.FromArgb(a, 255, 255, 255); }
    }

    // Dessine un bloc (cadre + libellé + valeur [+ barre]) à (X, Y) et renvoie son rectangle
    public static RectangleF Bloc(Graphics g, Block b, object v, Theme th)
    {
        var sf = StringFormat.GenericTypographic;
        using var ff = new FontFamily(Police(th.Font));
        var gras = ff.IsStyleAvailable(FontStyle.Bold) ? FontStyle.Bold : FontStyle.Regular;
        var normal = ff.IsStyleAvailable(FontStyle.Regular) ? FontStyle.Regular : FontStyle.Bold;
        float vs = Math.Max(10f, b.Size), ls = Math.Max(9f, b.Size * 0.5f), pad = Math.Max(6f, b.Size * 0.3f);
        using var fv = new Font(ff, vs, gras, GraphicsUnit.Pixel);
        using var fl = new Font(ff, ls, normal, GraphicsUnit.Pixel);

        string valeur = Valeur(b, v);
        string label = (b.Label ?? "").Trim().ToUpperInvariant();
        bool bar = b.Type == "bar";
        SizeF sv = g.MeasureString(valeur, fv, PointF.Empty, sf);
        SizeF sl = label.Length == 0 ? SizeF.Empty : g.MeasureString(label, fl, PointF.Empty, sf);
        float barH = bar ? Math.Max(6f, b.Size * 0.28f) : 0f;
        float w = Math.Max(Math.Max(sv.Width, sl.Width), bar ? b.Width : 0f) + pad * 2f;
        float h = pad * 2f + sv.Height + (label.Length == 0 ? 0f : sl.Height + 2f) + (bar ? barH + pad * 0.6f : 0f);
        var r = new RectangleF(b.X, b.Y, w, h);

        using (var path = Cadre(r, th.Frame, pad))
        using (var fond = new SolidBrush(Hex(th.Panel, th.PanelAlpha)))
            g.FillPath(fond, path);
        Trait(g, r, th, pad);

        float y = r.Y + pad;
        if (label.Length > 0)
        {
            using var lb = new SolidBrush(Hex(th.Label));
            g.DrawString(label, fl, lb, r.X + pad, y, sf);
            y += sl.Height + 2f;
        }
        using (var vb = new SolidBrush(b.Themed ? Hex(th.Value) : Hex(b.Color)))
            g.DrawString(valeur, fv, vb, r.X + pad, y, sf);
        y += sv.Height + pad * 0.6f;

        if (bar) Barre(g, th, b, v, r.X + pad, y, r.Width - pad * 2f, barH);
        return r;
    }

    static GraphicsPath Cadre(RectangleF r, string frame, float cut)
    {
        var p = new GraphicsPath();
        if (frame == "round")
        {
            float d = Math.Min(cut * 2f, Math.Min(r.Width, r.Height));
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
        }
        else if (frame == "chamfer")
        {
            p.AddPolygon(new[]
            {
                new PointF(r.X + cut, r.Y), new PointF(r.Right, r.Y), new PointF(r.Right, r.Bottom - cut),
                new PointF(r.Right - cut, r.Bottom), new PointF(r.X, r.Bottom), new PointF(r.X, r.Y + cut)
            });
        }
        else p.AddRectangle(r);
        return p;
    }

    static void Trait(Graphics g, RectangleF r, Theme th, float cut)
    {
        switch (th.Frame)
        {
            case "bracket":
                {
                    float L = cut * 1.8f;
                    using var pen = new Pen(Hex(th.Accent), 2f);
                    g.DrawLine(pen, r.X, r.Y + L, r.X, r.Y);
                    g.DrawLine(pen, r.X, r.Y, r.X + L, r.Y);
                    g.DrawLine(pen, r.Right - L, r.Y, r.Right, r.Y);
                    g.DrawLine(pen, r.Right, r.Y, r.Right, r.Y + L);
                    g.DrawLine(pen, r.X, r.Bottom - L, r.X, r.Bottom);
                    g.DrawLine(pen, r.X, r.Bottom, r.X + L, r.Bottom);
                    g.DrawLine(pen, r.Right - L, r.Bottom, r.Right, r.Bottom);
                    g.DrawLine(pen, r.Right, r.Bottom - L, r.Right, r.Bottom);
                    using var fin = new Pen(Hex(th.Accent, 60), 1f);
                    g.DrawRectangle(fin, r.X, r.Y, r.Width, r.Height);
                    break;
                }
            case "line":
                {
                    using var pen = new Pen(Hex(th.Accent), 1.5f);
                    g.DrawLine(pen, r.X, r.Y, r.Right, r.Y);
                    g.DrawLine(pen, r.X, r.Bottom, r.Right, r.Bottom);
                    using var tick = new Pen(Hex(th.Accent), 4f);
                    g.DrawLine(tick, r.X, r.Y, r.X + cut * 2f, r.Y);
                    break;
                }
            default:
                {
                    using var path = Cadre(r, th.Frame, cut);
                    using var pen = new Pen(Hex(th.Accent, 220), th.Frame == "chamfer" ? 2f : 1.5f);
                    g.DrawPath(pen, path);
                    break;
                }
        }
    }

    static void Barre(Graphics g, Theme th, Block b, object v, float x, float y, float w, float h)
    {
        double ratio = 0;
        if (v != null && v is not string && v is not bool && v is not Enum && v is IConvertible)
            ratio = Math.Clamp(Convert.ToDouble(v) * b.Mul / Math.Max(1e-9, b.Max), 0, 1);
        var plein = b.Themed ? Hex(th.Accent) : Hex(b.Color);
        var vide = Hex(th.Accent, 45);
        if (th.Bar == "seg")
        {
            int n = Math.Max(6, (int)(w / (h * 1.5f)));
            float gap = 2f, sw = (w - gap * (n - 1)) / n;
            int rempli = (int)Math.Round(ratio * n);
            for (int i = 0; i < n; i++)
            {
                using var br = new SolidBrush(i < rempli ? plein : vide);
                g.FillRectangle(br, x + i * (sw + gap), y, sw, h);
            }
        }
        else
        {
            using var rail = new SolidBrush(vide);
            using var fill = new SolidBrush(plein);
            g.FillRectangle(rail, x, y, w, h);
            g.FillRectangle(fill, x, y, (float)(w * ratio), h);
        }
    }
}
