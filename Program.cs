using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Linq;
using System.Net;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading.Tasks;
using Google.Protobuf;
using Google.Protobuf.Reflection;
using Grpc.Core;
using Grpc.Net.Client;
using Sc.Game.Telemetry.V1;
using Valve.VR;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DXGI;

const int W = 1024, H = 576;
const int OW = 640, OH = 192; // panneau d'un bloc indépendant
const int SS = 2; // sur-échantillonnage des textures (net même sur un grand panneau)
const string LayoutFile = "layout.json";

Donnees.Init(args); // dossier %AppData%\ScHud, journal, DLL OpenVR, layout par défaut
if (!Donnees.Unique()) return; // déjà lancé : on ouvre juste l'éditeur
if (Donnees.Passphrase() == null) Donnees.Demander(); // premier lancement

var paths = Catalogue(TelemetryStreamResponse.Descriptor, "").ToList();
File.WriteAllLines("catalogue.txt", paths);
string Trouver(string fin) => paths.FirstOrDefault(p => p.Contains(fin)) ?? Alerte(fin);
var deja = new HashSet<string>();
Console.WriteLine($"SC VR HUD v{Fenetre.Version}");
string Alerte(string s) { if (deja.Add(s)) Console.WriteLine($"Champ introuvable : {s}"); return "?"; }
var pLoco = Trouver("locomotion");
var pOper = Trouver("operator_mode");
var pMaster = Trouver("master_mode.mode");

var err = EVRInitError.None;
OpenVR.Init(ref err, EVRApplicationType.VRApplication_Overlay);
if (err != EVRInitError.None)
{
    Donnees.Erreur($"Cannot connect to SteamVR ({err}).\nStart SteamVR, then launch SC HUD again.");
    return;
}
// SteamVR peut garder la clé d'un overlay quelques secondes après la fermeture d'une ancienne instance : on réessaie
ulong CreerOverlay(string cle, string nom, int essais)
{
    ulong hh = 0;
    for (int i = 1; i <= essais; i++)
    {
        var e = OpenVR.Overlay.CreateOverlay(cle, nom, ref hh);
        if (e == EVROverlayError.None) { Console.WriteLine($"Overlay '{cle}' created"); return hh; }
        Console.WriteLine($"Overlay '{cle}' : {e} (attempt {i}/{essais})");
        if (i < essais) System.Threading.Thread.Sleep(1000);
    }
    return 0;
}
ulong h = CreerOverlay("local.schud", "SC HUD", 15);
ulong h2 = CreerOverlay("local.schud.space", "SC HUD espace", 15);
if (h == 0 || h2 == 0)
{
    Donnees.Erreur("SteamVR refused to create the HUD overlays (key already in use?).\nClose any other SC HUD, wait a few seconds, then launch it again.\nDetails: " + System.IO.Path.Combine(Donnees.Dir, "schud.log"));
    return;
}

using var device = D3D11.D3D11CreateDevice(DriverType.Hardware, DeviceCreationFlags.BgraSupport);
var desc = new Texture2DDescription
{
    Width = W * SS, Height = H * SS, MipLevels = 1, ArraySize = 1,
    Format = Format.B8G8R8A8_UNorm,
    SampleDescription = new SampleDescription(1, 0),
    Usage = ResourceUsage.Default,
    BindFlags = BindFlags.ShaderResource | BindFlags.RenderTarget,
    MiscFlags = ResourceOptionFlags.Shared
};
using var texture = device.CreateTexture2D(desc);
using var texture2 = device.CreateTexture2D(desc);

var config = new Config();
var optLire = new JsonSerializerOptions { PropertyNameCaseInsensitive = true, ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };
var stamp = DateTime.MinValue;
var last = DateTime.MinValue;
string shown = null, contexte = null;
float maxFace = 0;
var seulsOv = new Dictionary<string, (ulong ov, ID3D11Texture2D tex)>();
var etatMasque = new Dictionary<string, bool>();

IMessage dernier = null;
_ = Task.Run(Servir);
Fenetre.Demarrer("http://localhost:8080/", args.Contains("--tray"));

var avertiPass = false;
while (true)
{
    try
    {
        var pass = Donnees.Passphrase();
        if (pass == null)
        {
            if (!avertiPass) { Console.WriteLine("No telemetry passphrase set (tray menu > Telemetry passphrase...)."); avertiPass = true; }
            await Task.Delay(2000);
            continue;
        }
        avertiPass = false;
        using var channel = GrpcChannel.ForAddress("http://127.0.0.1:50051");
        var client = new GameTelemetryService.GameTelemetryServiceClient(channel);
        var headers = new Metadata { { "authorization", $"Bearer {pass}" } };
        using var call = client.TelemetryStream(new TelemetryStreamRequest(), headers);
        while (await call.ResponseStream.MoveNext(default))
        {
            dernier = call.ResponseStream.Current;
            if ((DateTime.UtcNow - last).TotalMilliseconds < 100) continue; // 10 Hz max
            last = DateTime.UtcNow;
            Recharger();
            Afficher(call.ResponseStream.Current);
        }
    }
    catch (Exception e) { Console.WriteLine(e.Message); Masquer(); }
    await Task.Delay(2000);
}

void Recharger()
{
    var t = File.GetLastWriteTimeUtc(LayoutFile);
    if (t == stamp) return;
    try
    {
        config = JsonSerializer.Deserialize<Config>(File.ReadAllText(LayoutFile),
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true, ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
        stamp = t;
        Rendu.En = config.Lang == "en";
        shown = null;
        OpenVR.Overlay.SetOverlayWidthInMeters(h, config.Width);
        var m = new HmdMatrix34_t { m0 = 1, m5 = 1, m10 = 1, m7 = config.OffsetY, m11 = -config.Distance };
        OpenVR.Overlay.SetOverlayTransformTrackedDeviceRelative(h, OpenVR.k_unTrackedDeviceIndex_Hmd, ref m);
        Placer();
        foreach (var b in config.Default.Values.Concat(config.Ships.Values.SelectMany(s => s.Modes.Values)).SelectMany(x => x))
        {
            var p = string.Join(".", b.Data.Split('.').Where(s => !int.TryParse(s, out _)));
            if (!paths.Contains(b.Data) && !paths.Contains(p)) Alerte(b.Data);
        }
        Console.WriteLine("layout.json chargé");
    }
    catch (Exception e) { Console.WriteLine($"layout.json : {e.Message}"); } // garde l'ancien
}

string Mode(IMessage f)
{
    var loco = Lire(f, pLoco)?.ToString() ?? "";
    var oper = Lire(f, pOper)?.ToString() ?? "";
    var master = Lire(f, pMaster)?.ToString() ?? "";
    if (loco.EndsWith("Foot") || loco.EndsWith("Eva")) return "FOOT";
    if (oper.EndsWith("Mining")) return "MIN";
    if (oper.EndsWith("Salvage")) return "SAL";
    if (master.Contains("Nav")) return "NAV";
    return Lire(f, "vehicle.state.class_name") is string s && s != "" ? "SCM" : "FOOT";
}

void Afficher(TelemetryStreamResponse f)
{
    if (f.Game == null || f.Game.State != GameState.InGame || f.Game.MenuOpen) { Masquer(); return; }

    var mode = Mode(f);
    var ship = Lire(f, "vehicle.state.class_name") as string ?? "";
    if (contexte != $"{mode} {ship}") Console.WriteLine($"Mode {mode}, vaisseau '{ship}', thème {CodeTheme(f)}");
    contexte = $"{mode} {ship}";

    if (Lire(f, "vehicle.state.shields.faces") is IList fl)
        foreach (var x in fl)
            if (x is float fv && fv > maxFace + 0.001f) { maxFace = fv; Console.WriteLine($"Face max observée : {fv * 100:0}%"); }

    List<Block> Choisir(string m) =>
        mode != "FOOT" && config.Ships.TryGetValue(ship, out var s) && s.Enabled && s.Modes.TryGetValue(m, out var c) ? c
        : config.Default.TryGetValue(m, out var d) ? d : new List<Block>();

    var blocs = Choisir(mode);
    blocs = blocs.Where(b => Visible(b, f)).ToList(); // blocs masqués (seuil atteint / pas de valeur)

    var tete = blocs.Where(b => !EstSeul(b) && b.Anchor != "space").ToList();
    var espace = blocs.Where(b => !EstSeul(b) && b.Anchor == "space").ToList();
    var seuls = blocs.Where(EstSeul).ToList();
    var signature = contexte + string.Join("|", blocs.Select(b => b.Anchor + b.Own + Texte(b, Lire(f, b.Data))));
    if (signature == shown) return;
    shown = signature;
    Envoyer(h, texture, tete, f, W, H);
    Envoyer(h2, texture2, espace, f, W, H);

    var utilises = new HashSet<string>();
    foreach (var bl in seuls)
    {
        if (!utilises.Add(bl.Id)) continue;
        var (ov, tex) = ObtenirSeul(bl.Id);
        PlacerSeul(ov, bl);
        var copie = bl.Copie();
        copie.X = 8; copie.Y = 8;
        Envoyer(ov, tex, new List<Block> { copie }, f, OW, OH);
    }
    foreach (var kv in seulsOv)
        if (!utilises.Contains(kv.Key)) OpenVR.Overlay.HideOverlay(kv.Value.ov);
}

static bool EstSeul(Block b) => b.Own && b.Id != "";

static bool Num(object v, out double d)
{
    d = 0;
    if (v == null || v is string || v is bool || v is Enum) return false;
    if (v is IConvertible) { try { d = Convert.ToDouble(v); return true; } catch { } }
    return false;
}
static bool Vide(object v) =>
    v == null || (v is string s && s.Length == 0)
    || (v is IEnumerable e && v is not string && !e.Cast<object>().Any())
    || (Num(v, out var d) && d == 0);

// Seuil : celui du bloc, sinon la valeur max de l'objet (frère « .max » d'un « .current », sinon le max de la barre)
double Seuil(Block b, IMessage f)
{
    if (b.HideAt.HasValue) return b.HideAt.Value;
    if (b.Data.EndsWith(".current") && Num(Lire(f, b.Data[..^8] + ".max"), out var m)) return m * b.Mul;
    return b.Max;
}

bool Visible(Block b, IMessage f)
{
    if (f == null || (!b.HideOn && !b.HideEmpty)) return true;
    var v = Lire(f, b.Data);
    bool visible = true;
    string info = "";
    if (b.HideEmpty && Vide(v)) { visible = false; info = "vide"; }
    if (visible && b.HideOn)
    {
        int dec = Math.Max(0, b.Decimals);
        double s = Math.Round(Seuil(b, f), dec);
        // une liste (ex. les 4 faces du bouclier) est masquée quand TOUTES ses valeurs atteignent le seuil
        var nums = new List<double>();
        if (v is IEnumerable e && v is not string) { foreach (var o in e) if (Num(o, out var dn)) nums.Add(Math.Round(dn * b.Mul, dec)); }
        else if (Num(v, out var d1)) nums.Add(Math.Round(d1 * b.Mul, dec));
        if (nums.Count > 0)
        {
            bool atteint = nums.All(x => b.HideOp == "le" ? x <= s : x >= s);
            if (atteint) visible = false;
            info = $"valeur {string.Join("/", nums)} vs seuil {s}";
        }
        else info = $"valeur non numérique ({v?.GetType().Name ?? "null"})";
    }
    // journal : uniquement quand l'état change, pour comprendre pourquoi un bloc apparaît ou non
    if (!etatMasque.TryGetValue(b.Data, out var avant) || avant != visible)
    {
        etatMasque[b.Data] = visible;
        Console.WriteLine($"Masquage {b.Data} : {(visible ? "visible" : "masqué")} ({info})");
    }
    return visible;
}

(ulong ov, ID3D11Texture2D tex) ObtenirSeul(string id)
{
    if (seulsOv.TryGetValue(id, out var x)) return x;
    ulong ov = 0;
    OpenVR.Overlay.CreateOverlay("local.schud.own." + id, "SC HUD " + id, ref ov);
    var d2 = desc;
    d2.Width = OW * SS; d2.Height = OH * SS;
    var tex = device.CreateTexture2D(d2);
    return seulsOv[id] = (ov, tex);
}

void PlacerSeul(ulong ov, Block b)
{
    OpenVR.Overlay.SetOverlayWidthInMeters(ov, b.PWidth);
    if (b.Anchor == "space")
    {
        var m = MatriceEspace(b.Pose, b.PDistance, b.POffsetX, b.POffsetY);
        OpenVR.Overlay.SetOverlayTransformAbsolute(ov, ETrackingUniverseOrigin.TrackingUniverseSeated, ref m);
    }
    else
    {
        var m = new HmdMatrix34_t { m0 = 1, m5 = 1, m10 = 1, m3 = b.POffsetX, m7 = b.POffsetY, m11 = -b.PDistance };
        OpenVR.Overlay.SetOverlayTransformTrackedDeviceRelative(ov, OpenVR.k_unTrackedDeviceIndex_Hmd, ref m);
    }
}

void Envoyer(ulong ov, ID3D11Texture2D tex, List<Block> liste, IMessage f, int bw, int bh)
{
    if (liste.Count == 0) { OpenVR.Overlay.HideOverlay(ov); return; }
    using var bmp = Dessiner(liste, f, bw, bh, null, null, SS);
    var data = bmp.LockBits(new Rectangle(0, 0, bmp.Width, bmp.Height), ImageLockMode.ReadOnly, bmp.PixelFormat);
    device.ImmediateContext.UpdateSubresource(tex, 0, null, data.Scan0, (uint)(bmp.Width * 4), 0);
    bmp.UnlockBits(data);
    device.ImmediateContext.Flush();
    var t = new Texture_t { handle = tex.NativePointer, eType = ETextureType.DirectX, eColorSpace = EColorSpace.Auto };
    var e = OpenVR.Overlay.SetOverlayTexture(ov, ref t);
    if (e != EVROverlayError.None) Console.WriteLine($"Overlay : {e}");
    OpenVR.Overlay.ShowOverlay(ov);
}

void Placer()
{
    OpenVR.Overlay.SetOverlayWidthInMeters(h, config.Width);
    OpenVR.Overlay.SetOverlayWidthInMeters(h2, config.Width);
    var m = MatriceEspace(config.Space, config.Distance, 0, config.OffsetY);
    OpenVR.Overlay.SetOverlayTransformAbsolute(h2, ETrackingUniverseOrigin.TrackingUniverseSeated, ref m);
}

// Panneau fixé dans l'espace : position = point d'ancrage + regard × distance (+ décalages),
// recalculée à chaque réglage ; orientation = face à la tête, inclinaison comprise
static HmdMatrix34_t MatriceEspace(Space sp, float distance, float offsetX, float offsetY)
{
    float fx, fy, fz, hx, hy, hz;
    if (sp.Abs)
    {
        // pose absolue : le centre du panneau est (X,Y,Z), on tourne autour de ce centre
        float cp = MathF.Cos(sp.Pitch);
        fx = -MathF.Sin(sp.Yaw) * cp; fy = MathF.Sin(sp.Pitch); fz = -MathF.Cos(sp.Yaw) * cp;
        hx = sp.X; hy = sp.Y; hz = sp.Z; distance = 0; offsetX = 0; offsetY = 0;
    }
    else if (!sp.Base)
    {
        float c0 = MathF.Cos(sp.Yaw), n0 = MathF.Sin(sp.Yaw);
        return new HmdMatrix34_t { m0 = c0, m2 = n0, m5 = 1, m8 = -n0, m10 = c0, m3 = sp.X, m7 = sp.Y, m11 = sp.Z };
    }
    else { fx = sp.FX; fy = sp.FY; fz = sp.FZ; hx = sp.HX; hy = sp.HY; hz = sp.HZ; }
    float l = MathF.Sqrt(fx * fx + fy * fy + fz * fz);
    if (l < 0.001f) { fx = 0; fy = 0; fz = -1; l = 1; }
    fx /= l; fy /= l; fz /= l;
    float rx = -fz, rz = fx, rl = MathF.Sqrt(rx * rx + rz * rz);
    if (rl < 0.01f) { rx = 1; rz = 0; rl = 1; }
    rx /= rl; rz /= rl;
    float zx = -fx, zy = -fy, zz = -fz;
    float yx = zy * rz, yy = zz * rx - zx * rz, yz = -zy * rx;
    return new HmdMatrix34_t
    {
        m0 = rx, m1 = yx, m2 = zx, m3 = hx + fx * distance + rx * offsetX,
        m4 = 0,  m5 = yy, m6 = zy, m7 = hy + fy * distance + offsetY,
        m8 = rz, m9 = yz, m10 = zz, m11 = hz + fz * distance + rz * offsetX
    };
}

// Tête dans l'espace assis (pour la vue du dessus de l'éditeur)
object LireTete()
{
    try
    {
        var poses = new TrackedDevicePose_t[OpenVR.k_unMaxTrackedDeviceCount];
        OpenVR.System.GetDeviceToAbsoluteTrackingPose(ETrackingUniverseOrigin.TrackingUniverseSeated, 0, poses);
        var p = poses[OpenVR.k_unTrackedDeviceIndex_Hmd];
        if (!p.bPoseIsValid) return null;
        var t = p.mDeviceToAbsoluteTracking;
        return new { x = t.m3, y = t.m7, z = t.m11, fx = -t.m2, fy = -t.m6, fz = -t.m10 };
    }
    catch { return null; }
}

// Point d'ancrage = tête actuelle, direction = regard actuel (inclinaison comprise)
Space PoseDevant(float distance, float offsetY)
{
    var poses = new TrackedDevicePose_t[OpenVR.k_unMaxTrackedDeviceCount];
    OpenVR.System.GetDeviceToAbsoluteTrackingPose(ETrackingUniverseOrigin.TrackingUniverseSeated, 0, poses);
    var p = poses[OpenVR.k_unTrackedDeviceIndex_Hmd];
    if (!p.bPoseIsValid) return null;
    var t = p.mDeviceToAbsoluteTracking;
    float fx = -t.m2, fy = -t.m6, fz = -t.m10;
    float l = MathF.Sqrt(fx * fx + fy * fy + fz * fz);
    if (l < 0.01f) return null;
    fx /= l; fy /= l; fz /= l;
    return new Space
    {
        Abs = true,
        X = t.m3 + fx * distance, Y = t.m7 + fy * distance + offsetY, Z = t.m11 + fz * distance,
        Yaw = MathF.Atan2(-fx, -fz), Pitch = MathF.Asin(Math.Clamp(fy, -1f, 1f))
    };
}

// id vide = panneau « espace » global ; sinon le panneau du bloc indépendant (passe en ancrage espace)
void Ancrer(string id)
{
    var cur = JsonSerializer.Deserialize<Config>(File.ReadAllText(LayoutFile), optLire);
    if (string.IsNullOrEmpty(id))
    {
        var p = PoseDevant(cur.Distance, cur.OffsetY);
        if (p == null) return;
        cur.Space = p;
    }
    else
    {
        var tous = cur.Default.Values.Concat(cur.Ships.Values.SelectMany(sh => sh.Modes.Values))
            .SelectMany(x => x).Where(bl => bl.Id == id).ToList();
        if (tous.Count == 0) return;
        var p = PoseDevant(tous[0].PDistance, tous[0].POffsetY);
        if (p == null) return;
        foreach (var bl in tous) { bl.Pose = p; bl.Anchor = "space"; }
    }
    var json = JsonSerializer.Serialize(cur, new JsonSerializerOptions { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
    File.WriteAllText(LayoutFile + ".tmp", json);
    File.Move(LayoutFile + ".tmp", LayoutFile, true);
}

// Code du thème : réglage du vaisseau > réglage global > constructeur (préfixe de la classe)
string CodeTheme(IMessage f)
{
    string ship = f == null ? "" : Lire(f, "vehicle.state.class_name") as string ?? "";
    string mode = f == null ? "SCM" : Mode(f);
    if (ship != "" && config.Ships.TryGetValue(ship, out var sh) && !string.IsNullOrEmpty(sh.Theme) && sh.Theme != "auto")
        return sh.Theme.ToUpperInvariant();
    string code = (config.Theme ?? "auto").ToUpperInvariant();
    if (code != "AUTO" && code != "") return code;
    if (mode == "FOOT" || ship == "") return "DEFAULT";
    int i = ship.IndexOf('_');
    return (i > 0 ? ship.Substring(0, i) : ship).ToUpperInvariant();
}

Theme Resoudre(string code)
{
    code = (code ?? "").ToUpperInvariant();
    if (config.Themes.TryGetValue(code, out var t)) return t;
    return Defauts.Themes.TryGetValue(code, out var d) ? d : Defauts.Themes["DEFAULT"];
}

Bitmap Dessiner(List<Block> blocs, IMessage f, int bw = 0, int bh = 0, Theme th = null, List<RectangleF> boxes = null, int s = 1)
{
    th ??= Resoudre(CodeTheme(f));
    var vals = blocs.Select(b => f == null ? null : Lire(f, b.Data)).ToList();
    var bmp = new Bitmap((bw == 0 ? W : bw) * s, (bh == 0 ? H : bh) * s, PixelFormat.Format32bppArgb);
    using (var g = Graphics.FromImage(bmp))
    {
        Rendu.Preparer(g);
        g.ScaleTransform(s, s);
        for (int i = 0; i < blocs.Count; i++)
        {
            var r = Rendu.Bloc(g, blocs[i], vals[i], th);
            boxes?.Add(r);
        }
    }
    return bmp;
}

// Éditeur : http://localhost:8080 (accessible depuis ce PC seulement)
async Task Servir()
{
    var srv = new HttpListener();
    srv.Prefixes.Add("http://localhost:8080/");
    srv.Start();
    Console.WriteLine("Éditeur : http://localhost:8080");
    var opt = new JsonSerializerOptions { PropertyNameCaseInsensitive = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
    while (true)
    {
        var ctx = await srv.GetContextAsync();
        var req = ctx.Request;
        var res = ctx.Response;
        try
        {
            var route = req.Url.AbsolutePath;
            byte[] corps = Array.Empty<byte>();
            // l'en-tête bloque les écritures venant d'un autre site web
            if (req.HttpMethod != "GET" && req.Headers["X-ScHud"] != "1") res.StatusCode = 403;
            else if (route == "/") { res.ContentType = "text/html; charset=utf-8"; corps = Donnees.Editeur(); }
            else if (route == "/api/state")
            {
                var f = dernier;
                res.ContentType = "application/json";
                corps = JsonSerializer.SerializeToUtf8Bytes(new {
                    paths,
                    version = Fenetre.Version,
                    mode = f == null ? "" : Mode(f),
                    ship = f == null ? "" : Lire(f, "vehicle.state.class_name") as string ?? "",
                    manufacturer = f == null ? "" : Lire(f, "vehicle.state.manufacturer") as string ?? "",
                    theme = CodeTheme(f),
                    defauts = Defauts.Themes,
                    hmd = LireTete() }, opt);
            }
            else if (route == "/api/layout" && req.HttpMethod == "GET") { res.ContentType = "application/json"; corps = File.ReadAllBytes(LayoutFile); }
            else if (route == "/api/layout" && req.HttpMethod == "PUT")
            {
                var json = await new StreamReader(req.InputStream, System.Text.Encoding.UTF8).ReadToEndAsync();
                JsonSerializer.Deserialize<Config>(json, opt); // refuse un JSON invalide
                File.WriteAllText(LayoutFile + ".tmp", json);
                File.Move(LayoutFile + ".tmp", LayoutFile, true);
            }
            else if (route == "/api/head") { res.ContentType = "application/json"; corps = JsonSerializer.SerializeToUtf8Bytes(LireTete()); }
            else if (route == "/api/preview")
            {
                var blocs = await JsonSerializer.DeserializeAsync<List<Block>>(req.InputStream, opt);
                var tc = req.QueryString["theme"];
                var boxes = new List<RectangleF>();
                int ps = int.TryParse(req.QueryString["s"], out var q0) ? Math.Clamp(q0, 1, 4) : 3;
                // w / h : taille logique de la texture (panneau indépendant = 640x192), sinon 1024x576
                int pw = int.TryParse(req.QueryString["w"], out var q1) ? Math.Clamp(q1, 16, 2048) : 0;
                int ph = int.TryParse(req.QueryString["h"], out var q2) ? Math.Clamp(q2, 16, 2048) : 0;
                using var img = Dessiner(blocs, dernier, pw, ph, string.IsNullOrEmpty(tc) ? null : Resoudre(tc), boxes, ps);
                using var ms = new MemoryStream();
                img.Save(ms, ImageFormat.Png);
                res.Headers["X-Boxes"] = JsonSerializer.Serialize(boxes.Select(q => new { x = (int)q.X, y = (int)q.Y, w = (int)Math.Ceiling(q.Width), h = (int)Math.Ceiling(q.Height) }));
                res.ContentType = "image/png";
                corps = ms.ToArray();
            }
            else if (route == "/api/anchor") Ancrer(req.QueryString["id"]);
            else res.StatusCode = 404;
            await res.OutputStream.WriteAsync(corps);
        }
        catch (Exception e) { Console.WriteLine($"Éditeur : {e.Message}"); try { res.StatusCode = 500; } catch { } }
        finally { res.Close(); }
    }
}

void Masquer()
{
    shown = null;
    OpenVR.Overlay.HideOverlay(h);
    OpenVR.Overlay.HideOverlay(h2);
    foreach (var kv in seulsOv) OpenVR.Overlay.HideOverlay(kv.Value.ov);
}

static string Texte(Block b, object v) => $"{b.Label} {Rendu.Valeur(b, v)}".Trim();

static IEnumerable<string> Catalogue(MessageDescriptor d, string prefix)
{
    foreach (var f in d.Fields.InDeclarationOrder())
    {
        var path = prefix + f.Name;
        if (f.IsMap) continue;
        if (f.FieldType == FieldType.Message)
        {
            if (prefix.Count(c => c == '.') >= 8) { yield return path; continue; }
            if (f.IsRepeated)
            {
                for (int i = 0; i < 6; i++)
                    foreach (var p in Catalogue(f.MessageType, path + "." + i + ".")) yield return p;
            }
            else
                foreach (var p in Catalogue(f.MessageType, path + ".")) yield return p;
        }
        else
        {
            yield return path;
            if (f.IsRepeated) for (int i = 0; i < 4; i++) yield return path + "." + i;
        }
    }
}

// "a.b.c", ou "a.liste.0" pour un élément de liste
static object Lire(IMessage msg, string path)
{
    object cur = msg;
    foreach (var name in path.Split('.'))
    {
        if (cur is IList l) { cur = int.TryParse(name, out var i) && i >= 0 && i < l.Count ? l[i] : null; continue; }
        if (cur is not IMessage m) return null;
        var f = m.Descriptor.FindFieldByName(name);
        if (f == null || (f.HasPresence && !f.Accessor.HasValue(m))) return null;
        cur = f.Accessor.GetValue(m);
    }
    return cur;
}

class Config
{
    public float Width { get; set; } = 0.9f;
    public float Distance { get; set; } = 1f;
    public float OffsetY { get; set; } = -0.05f;
    public string Theme { get; set; } = "auto";
    public string Lang { get; set; } = "en";
    public Dictionary<string, Theme> Themes { get; set; } = new();
    public Space Space { get; set; } = new();
    public Dictionary<string, List<Block>> Default { get; set; } = new();
    public Dictionary<string, Ship> Ships { get; set; } = new();
}
class Space
{
    public float X { get; set; }
    public float Y { get; set; } = 1f;
    public float Z { get; set; } = -1f;
    public float Yaw { get; set; }
    public bool Abs { get; set; }   // pose absolue : centre du panneau (X,Y,Z) + Yaw/Pitch
    public float Pitch { get; set; }
    public bool Base { get; set; }
    public float HX { get; set; }
    public float HY { get; set; }
    public float HZ { get; set; }
    public float FX { get; set; }
    public float FY { get; set; }
    public float FZ { get; set; }
}
class Ship
{
    public bool Enabled { get; set; }
    public string Label { get; set; } = "";
    public string Theme { get; set; } = "";
    public Dictionary<string, List<Block>> Modes { get; set; } = new();
}
class Block
{
    public string Data { get; set; } = "";
    public string Label { get; set; } = "";
    public string Type { get; set; } = "text";
    public string Anchor { get; set; } = "head";
    public bool Own { get; set; }
    public string Id { get; set; } = "";
    public float PWidth { get; set; } = 0.5f;
    public float PDistance { get; set; } = 1f;
    public float POffsetX { get; set; }
    public float POffsetY { get; set; } = -0.05f;
    public Space Pose { get; set; } = new();
    public Block Copie() => (Block)MemberwiseClone();
    public float X { get; set; }
    public float Y { get; set; }
    public float Size { get; set; } = 28;
    public float Width { get; set; } = 180;
    public string Color { get; set; } = "#00FFFF";
    public bool Themed { get; set; } = true;
    public double Mul { get; set; } = 1;
    public double Max { get; set; } = 100;
    public int Decimals { get; set; }
    public string Unit { get; set; } = "";
    public bool HideOn { get; set; }          // masquer quand la valeur atteint le seuil
    public double? HideAt { get; set; }       // seuil (unité affichée) ; vide = valeur max de l'objet
    public string HideOp { get; set; } = "ge"; // ge : valeur >= seuil (pleine) | le : valeur <= seuil (vide)
    public bool HideEmpty { get; set; }       // masquer quand il n'y a pas de valeur (vide ou 0)
}
