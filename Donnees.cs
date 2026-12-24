using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

// Dossier de données (%AppData%\ScHud), journal, console de debug, passphrase,
// ressources embarquées (editor.html, openvr_api.dll, layout par défaut), instance unique.
static class Donnees
{
    public static string Dir;      // %AppData%\ScHud : layout.json, passphrase.txt, schud.log, native\openvr_api.dll
    public static string ExeDir;   // dossier de l'exécutable
    static string origine;         // dossier courant au lancement (dev : dossier du projet)
    static Mutex verrou;
    static StreamWriter ecran;
    static readonly Tee tee = new Tee();

    public static string PassFile { get { return Path.Combine(Dir, "passphrase.txt"); } }
    public static bool ConsoleOuverte { get { return ecran != null; } }

    [DllImport("kernel32.dll")] static extern bool AllocConsole();
    [DllImport("kernel32.dll")] static extern bool FreeConsole();
    [DllImport("kernel32.dll")] static extern IntPtr GetConsoleWindow();
    [DllImport("kernel32.dll")] static extern bool SetConsoleOutputCP(uint cp);
    [DllImport("user32.dll")] static extern IntPtr GetSystemMenu(IntPtr hWnd, bool revert);
    [DllImport("user32.dll")] static extern bool DeleteMenu(IntPtr hMenu, uint position, uint flags);

    // À appeler tout au début : dossier de travail, journal, openvr_api.dll, layout.json
    public static void Init(string[] args)
    {
        origine = Directory.GetCurrentDirectory();
        ExeDir = Path.GetDirectoryName(Environment.ProcessPath) ?? origine;
        Dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ScHud");
        Directory.CreateDirectory(Dir);
        Directory.SetCurrentDirectory(Dir); // layout.json, catalogue.txt... sont relatifs à ce dossier

        try
        {
            var log = Path.Combine(Dir, "schud.log");
            if (File.Exists(log) && new FileInfo(log).Length > 1000000) File.Move(log, log + ".old", true);
            tee.Fichier = new StreamWriter(new FileStream(log, FileMode.Append, FileAccess.Write, FileShare.ReadWrite), new UTF8Encoding(false)) { AutoFlush = true };
        }
        catch { }
        Console.SetOut(tee);
        Console.SetError(tee);

        AppDomain.CurrentDomain.UnhandledException += (s, e) =>
        {
            var ex = e.ExceptionObject as Exception;
            Erreur("Unexpected error: " + (ex != null ? ex.Message : e.ExceptionObject) + "\n\nDetails: " + Path.Combine(Dir, "schud.log"));
        };

        if (args.Contains("--debug")) ConsoleDebug(true);

        ExtraireOpenVR();
        PreparerLayout();
    }

    // Une seule instance : sinon on ouvre simplement l'éditeur dans le navigateur
    public static bool Unique()
    {
        bool neuf;
        verrou = new Mutex(true, @"Local\ScHud.SingleInstance", out neuf);
        if (!neuf)
        {
            try { Process.Start(new ProcessStartInfo("http://localhost:8080/") { UseShellExecute = true }); } catch { }
        }
        return neuf;
    }

    public static void Erreur(string message)
    {
        Console.WriteLine(message);
        try { MessageBox.Show(message, "SC HUD", MessageBoxButtons.OK, MessageBoxIcon.Error); } catch { }
    }

    // ---------- passphrase ----------
    // Ordre : variable d'environnement SC_HUD_PASSPHRASE, %AppData%\ScHud\passphrase.txt, ancien C:\temp\sc_passphrase.txt
    public static string Passphrase()
    {
        var env = Environment.GetEnvironmentVariable("SC_HUD_PASSPHRASE");
        if (!string.IsNullOrWhiteSpace(env)) return env.Trim();
        foreach (var f in new[] { PassFile, @"C:\temp\sc_passphrase.txt" })
        {
            try
            {
                if (File.Exists(f))
                {
                    var t = File.ReadAllText(f).Trim();
                    if (t.Length > 0) return t;
                }
            }
            catch { }
        }
        return null;
    }

    // Boîte de saisie de la passphrase. Retourne true si une nouvelle valeur a été enregistrée.
    public static bool Demander()
    {
        string saisie = null;
        ThreadStart montrer = () => { saisie = Dialogue(); };
        if (Thread.CurrentThread.GetApartmentState() == ApartmentState.STA) montrer();
        else
        {
            var t = new Thread(montrer);
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
            t.Join();
        }
        if (string.IsNullOrWhiteSpace(saisie)) return false;
        try { File.WriteAllText(PassFile, saisie.Trim()); return true; }
        catch (Exception e) { Erreur("Cannot save the passphrase: " + e.Message); return false; }
    }

    static string Dialogue()
    {
        Application.EnableVisualStyles();
        using (var f = new Form())
        {
            f.Text = "SC HUD – telemetry passphrase";
            f.FormBorderStyle = FormBorderStyle.FixedDialog;
            f.MaximizeBox = false; f.MinimizeBox = false;
            f.StartPosition = FormStartPosition.CenterScreen;
            f.ClientSize = new Size(470, 175);
            f.TopMost = true;
            var info = new Label
            {
                Left = 16, Top = 14, Width = 438, Height = 54, UseMnemonic = false,
                Text = "Enter the passphrase of the Star Citizen Game Telemetry API\n(Options > Comms, FOIP, VR & Head Tracking > Game Telemetry).\nIt is stored in " + PassFile
            };
            var tb = new TextBox { Left = 16, Top = 74, Width = 438, UseSystemPasswordChar = true };
            var voir = new CheckBox { Text = "Show", Left = 16, Top = 104, Width = 120 };
            voir.CheckedChanged += (s, e) => { tb.UseSystemPasswordChar = !voir.Checked; };
            var ok = new Button { Text = "Save", Left = 270, Top = 135, Width = 90, DialogResult = DialogResult.OK };
            var non = new Button { Text = "Cancel", Left = 364, Top = 135, Width = 90, DialogResult = DialogResult.Cancel };
            f.Controls.AddRange(new Control[] { info, tb, voir, ok, non });
            f.AcceptButton = ok;
            f.CancelButton = non;
            return f.ShowDialog() == DialogResult.OK ? tb.Text : null;
        }
    }

    // ---------- console de debug (aucune fenêtre console par défaut) ----------
    public static void ConsoleDebug(bool actif)
    {
        if (actif == (ecran != null)) return;
        if (actif)
        {
            AllocConsole();
            SetConsoleOutputCP(65001);
            ecran = new StreamWriter(Console.OpenStandardOutput(), new UTF8Encoding(false)) { AutoFlush = true };
            tee.Ecran = ecran;
            // la croix de la console fermerait tout le programme : on la désactive (SC_CLOSE = 0xF060)
            var menu = GetSystemMenu(GetConsoleWindow(), false);
            if (menu != IntPtr.Zero) DeleteMenu(menu, 0xF060, 0);
            Console.WriteLine("Debug console on. Turn it off from the tray menu.");
        }
        else
        {
            tee.Ecran = null;
            try { ecran.Dispose(); } catch { }
            ecran = null;
            FreeConsole();
        }
    }

    // ---------- ressources embarquées ----------
    static byte[] Ressource(string nom)
    {
        using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(nom))
        {
            if (s == null) return null;
            using (var m = new MemoryStream())
            {
                s.CopyTo(m);
                return m.ToArray();
            }
        }
    }

    // editor.html : version embarquée, ou %AppData%\ScHud\editor.html si on veut la surcharger
    public static byte[] Editeur()
    {
        try
        {
            var f = Path.Combine(Dir, "editor.html");
            if (File.Exists(f)) return File.ReadAllBytes(f);
        }
        catch { }
        return Ressource("editor.html") ?? Encoding.UTF8.GetBytes("editor.html is missing from this build.");
    }

    static void ExtraireOpenVR()
    {
        try
        {
            var data = Ressource("openvr_api.dll");
            string chemin;
            if (data != null)
            {
                chemin = Path.Combine(Dir, "native", "openvr_api.dll");
                Directory.CreateDirectory(Path.GetDirectoryName(chemin));
                if (!File.Exists(chemin) || new FileInfo(chemin).Length != data.Length || !File.ReadAllBytes(chemin).SequenceEqual(data))
                    File.WriteAllBytes(chemin, data);
            }
            else chemin = Path.Combine(ExeDir, "openvr_api.dll"); // build sans DLL embarquée : à côté de l'exe
            if (File.Exists(chemin))
            {
                var dll = chemin;
                NativeLibrary.SetDllImportResolver(Assembly.GetExecutingAssembly(),
                    (nom, asm, chercher) => nom.StartsWith("openvr_api") ? NativeLibrary.Load(dll) : IntPtr.Zero);
            }
        }
        catch (Exception e) { Console.WriteLine("openvr_api.dll : " + e.Message); }
    }

    // Premier lancement : layout.json migré depuis une ancienne version, sinon la disposition par défaut embarquée
    static void PreparerLayout()
    {
        try
        {
            var cible = Path.Combine(Dir, "layout.json");
            if (File.Exists(cible)) return;
            var sources = new[] { ExeDir, File.Exists(Path.Combine(origine, "ScHud.csproj")) ? origine : null };
            foreach (var d in sources)
            {
                if (d == null) continue;
                var src = Path.Combine(d, "layout.json");
                if (File.Exists(src))
                {
                    File.Copy(src, cible);
                    Console.WriteLine("layout.json migrated from " + d);
                    return;
                }
            }
            File.WriteAllBytes(cible, Ressource("layout.default.json") ?? Encoding.UTF8.GetBytes("{}"));
            Console.WriteLine("Default layout.json created in " + Dir);
        }
        catch (Exception e) { Console.WriteLine("layout.json : " + e.Message); }
    }

    // Sortie console -> fichier journal (+ console de debug si ouverte)
    sealed class Tee : TextWriter
    {
        public TextWriter Fichier;
        public TextWriter Ecran;
        public override Encoding Encoding { get { return Encoding.UTF8; } }
        public override void Write(char c) { try { if (Fichier != null) Fichier.Write(c); if (Ecran != null) Ecran.Write(c); } catch { } }
        public override void Write(string s) { try { if (Fichier != null) Fichier.Write(s); if (Ecran != null) Ecran.Write(s); } catch { } }
        public override void WriteLine(string s)
        {
            try
            {
                var l = DateTime.Now.ToString("HH:mm:ss ") + s;
                if (Fichier != null) Fichier.WriteLine(l);
                if (Ecran != null) Ecran.WriteLine(l);
            }
            catch { }
        }
        public override void Flush() { try { if (Fichier != null) Fichier.Flush(); if (Ecran != null) Ecran.Flush(); } catch { } }
    }
}
