using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

// Fenêtre de l'éditeur (WebView2) + icône dans la zone de notification
static class Fenetre
{
    public static readonly string Version =
        (System.Reflection.Assembly.GetExecutingAssembly().GetCustomAttributes(typeof(System.Reflection.AssemblyInformationalVersionAttribute), false) as System.Reflection.AssemblyInformationalVersionAttribute[])
            ?.FirstOrDefault()?.InformationalVersion?.Split('+')[0] ?? "dev";
    static Form form;
    static NotifyIcon icone;

    public static void Demarrer(string url, bool cache)
    {
        var t = new Thread(() =>
        {
            Application.EnableVisualStyles();
            form = new EditeurForm(url, cache);
            Application.Run(); // la boucle vit tant que le processus tourne
        });
        t.SetApartmentState(ApartmentState.STA);
        t.IsBackground = true;
        t.Start();
    }

    class EditeurForm : Form
    {
        readonly WebView2 web = new() { Dock = DockStyle.Fill };
        readonly string url;

        public EditeurForm(string url, bool cache)
        {
            this.url = url;
            Text = "SC HUD " + Version + " – editor";
            Width = 1500; Height = 950;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.FromArgb(11, 15, 20);
            Icon = Creer();
            Controls.Add(web);

            icone = new NotifyIcon { Icon = Icon, Text = "SC HUD", Visible = true };
            var menu = new ContextMenuStrip();
            menu.Items.Add("SC HUD " + Version).Enabled = false;
            menu.Items.Add("Open editor", null, (_, _) => Afficher());
            menu.Items.Add("Open in browser", null, (_, _) => Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }));
            menu.Items.Add("Always on top", null, (s, _) => { TopMost = !TopMost; ((ToolStripMenuItem)s).Checked = TopMost; });
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Telemetry passphrase...", null, (_, _) => Donnees.Demander());
            menu.Items.Add("Open data folder", null, (_, _) => Process.Start(new ProcessStartInfo(Donnees.Dir) { UseShellExecute = true }));
            var debug = new ToolStripMenuItem("Debug console") { CheckOnClick = true, Checked = Donnees.ConsoleOuverte };
            debug.Click += (_, _) => Donnees.ConsoleDebug(debug.Checked);
            menu.Items.Add(debug);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Quit", null, (_, _) => { icone.Visible = false; Environment.Exit(0); });
            icone.ContextMenuStrip = menu;
            icone.DoubleClick += (_, _) => Afficher();

            // fermer la fenêtre = réduire dans la zone de notification (le HUD continue)
            FormClosing += (_, e) => { if (e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; Hide(); } };
            Load += async (_, _) => await Init();
            if (!cache) Show(); // avec --tray : démarre caché, s'ouvre depuis l'icône
        }

        async System.Threading.Tasks.Task Init()
        {
            try
            {
                var dossier = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ScHud", "WebView2");
                var env = await CoreWebView2Environment.CreateAsync(null, dossier);
                await web.EnsureCoreWebView2Async(env);
                web.CoreWebView2.Settings.AreDefaultContextMenusEnabled = false; // menu clic droit = celui de l'éditeur
                web.CoreWebView2.NewWindowRequested += (_, e) => { e.Handled = true; Process.Start(new ProcessStartInfo(e.Uri) { UseShellExecute = true }); };
                web.Source = new Uri(url);
            }
            catch (Exception e)
            {
                Console.WriteLine("WebView2 unavailable: " + e.Message + " - opening the browser instead.");
                Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            }
        }

        void Afficher() { ShowInTaskbar = true; Show(); WindowState = FormWindowState.Normal; Activate(); }

        static Icon Creer()
        {
            using var bmp = new Bitmap(32, 32);
            using (var g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.Transparent);
                using var pen = new Pen(Color.FromArgb(53, 208, 238), 3f);
                g.DrawRectangle(pen, 3, 6, 25, 19);
                g.DrawLine(pen, 3, 15, 10, 15); g.DrawLine(pen, 21, 15, 28, 15); g.DrawLine(pen, 15, 6, 15, 12);
            }
            return Icon.FromHandle(bmp.GetHicon());
        }
    }
}
