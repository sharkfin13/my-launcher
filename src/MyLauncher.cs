using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

[assembly: System.Reflection.AssemblyTitle("HIRe launcher")]
[assembly: System.Reflection.AssemblyProduct("HIRe launcher")]
[assembly: System.Reflection.AssemblyVersion("1.7.0.0")]

class Item { public string Name, Kind, Path; }

static class Theme
{
    public static readonly Color Back = Color.FromArgb(16, 19, 31), Side = Color.FromArgb(11, 13, 22), Panel = Color.FromArgb(28, 33, 52),
        Text = Color.FromArgb(238, 240, 250), Dim = Color.FromArgb(140, 148, 176), Gold = Color.FromArgb(255, 200, 60), Play = Color.FromArgb(62, 201, 98);

    public static GraphicsPath Round(Rectangle r, int d)
    {
        var p = new GraphicsPath();
        p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure(); return p;
    }

    static Color Hsv(int h, double s, double v)
    {
        double c = v * s, x = c * (1 - Math.Abs((h / 60.0) % 2 - 1)), m = v - c, r = 0, g = 0, b = 0;
        if (h < 60) { r = c; g = x; } else if (h < 120) { r = x; g = c; } else if (h < 180) { g = c; b = x; }
        else if (h < 240) { g = x; b = c; } else if (h < 300) { r = x; b = c; } else { r = c; b = x; }
        return Color.FromArgb((int)((r + m) * 255), (int)((g + m) * 255), (int)((b + m) * 255));
    }

    // 名前から毎回同じ表紙の絵を作る(星・月・山・頭文字)
    public static void Cover(Graphics g, Rectangle r, Item item, float letterSize, bool letterRight)
    {
        int seed = 17; foreach (var ch in item.Name) seed = unchecked(seed * 31 + ch);
        var rnd = new Random(seed & 0x7fffffff);
        int hue = rnd.Next(360);
        using (var b = new LinearGradientBrush(new Rectangle(r.X, r.Y - 1, r.Width, r.Height + 2), Hsv(hue, .75, .28), Hsv((hue + 50) % 360, .7, .72), 90f))
            g.FillRectangle(b, r);
        using (var star = new SolidBrush(Color.FromArgb(170, 255, 255, 255)))
            for (int i = 0; i < r.Width / 14; i++) g.FillEllipse(star, r.X + rnd.Next(r.Width), r.Y + rnd.Next(Math.Max(1, r.Height / 2)), 2, 2);
        int moon = r.Height / 4;
        using (var m = new SolidBrush(Color.FromArgb(200, 255, 240, 200))) g.FillEllipse(m, r.X + (int)(r.Width * .12), r.Y + r.Height / 8, moon, moon);
        for (int layer = 0; layer < 3; layer++)
        {
            var pts = new List<Point> { new Point(r.X, r.Bottom) };
            int step = Math.Max(20, r.Width / (6 + layer * 2));
            for (int x = r.X; x <= r.Right + step; x += step)
                pts.Add(new Point(x, r.Y + (int)(r.Height * (.5 + layer * .15 + rnd.NextDouble() * .16))));
            pts.Add(new Point(r.Right + step, r.Bottom));
            using (var h = new SolidBrush(Hsv((hue + 20) % 360, .6, .34 - layer * .09))) g.FillPolygon(h, pts.ToArray());
        }
        var first = item.Name.Length > 0 ? item.Name.Substring(0, 1).ToUpper() : "?";
        using (var f = new Font("Yu Gothic UI", letterSize, FontStyle.Bold))
        using (var shade = new SolidBrush(Color.FromArgb(110, 0, 0, 0)))
        using (var white = new SolidBrush(Color.FromArgb(235, 255, 255, 255)))
        using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
        {
            var box = letterRight ? new Rectangle(r.Right - r.Height - 30, r.Y, r.Height, r.Height) : r;
            g.DrawString(first, f, shade, new Rectangle(box.X + 3, box.Y + 4, box.Width, box.Height), sf);
            g.DrawString(first, f, white, box, sf);
        }
    }
}

class Smooth : Panel
{
    public Smooth() { DoubleBuffered = true; ResizeRedraw = true; }
}

class Flow : FlowLayoutPanel
{
    public Flow() { DoubleBuffered = true; }
}

// ゲーム1本ぶんのカード
class Card : Control
{
    public Item Item;
    public bool Picked;
    bool hover;
    public Card() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true); Size = new Size(176, 168); Margin = new Padding(8); Cursor = Cursors.Hand; }
    protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.Clear(Theme.Back); g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        var r = new Rectangle(2, 2, Width - 5, Height - 5);
        using (var p = Theme.Round(r, 18))
        {
            g.SetClip(p);
            using (var b = new SolidBrush(hover ? Color.FromArgb(42, 49, 76) : Theme.Panel)) g.FillRectangle(b, r);
            Theme.Cover(g, new Rectangle(r.X, r.Y, r.Width, 116), Item, 36f, false);
            g.ResetClip();
            using (var pen = new Pen(Picked ? Theme.Gold : hover ? Theme.Dim : Theme.Panel, Picked ? 3f : 1f)) g.DrawPath(pen, p);
        }
        using (var name = new Font("Yu Gothic UI", 10.5f, FontStyle.Bold))
        using (var small = new Font("Yu Gothic UI", 8.5f))
        {
            TextRenderer.DrawText(g, Item.Name, name, new Rectangle(8, 120, Width - 16, 22), Theme.Text, TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            TextRenderer.DrawText(g, Item.Kind, small, new Rectangle(8, 142, Width - 16, 18), Item.Kind == "改造" ? Theme.Gold : Theme.Play, TextFormatFlags.NoPrefix);
        }
    }
}

class Launcher : Form
{
    const string Game = "ゲーム", Mod = "改造";
    readonly List<Item> items = new List<Item>();
    readonly Label status = new Label();
    readonly ComboBox target = new ComboBox();
    readonly string dataFile;
    readonly Smooth hero = new Smooth();
    readonly Flow grid = new Flow();
    readonly Panel tools = new Panel();
    readonly List<Button> nav = new List<Button>();
    readonly Button play, menuButton;
    readonly ContextMenuStrip menu = new ContextMenuStrip();
    Item selected;
    readonly SharePanel sharePanel;
    readonly Button pack;
    int page;

    Launcher()
    {
        var dir = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MyLauncher");
        Directory.CreateDirectory(dir);
        dataFile = System.IO.Path.Combine(dir, "list.txt");

        Text = "HIRe launcher";
        try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
        ClientSize = new Size(1060, 680);
        MinimumSize = new Size(900, 600);
        StartPosition = FormStartPosition.CenterScreen;
        Font = new Font("Yu Gothic UI", 10f);
        BackColor = Theme.Back;
        ForeColor = Theme.Text;
        AllowDrop = true;
        KeyPreview = true;

        // 左のメニュー
        var side = new Panel { Dock = DockStyle.Left, Width = 200, BackColor = Theme.Side };
        var logo = new Label { Text = "HIRe\nLAUNCHER", Font = new Font("Segoe UI", 18f, FontStyle.Bold), ForeColor = Theme.Gold, Left = 18, Top = 16, Width = 180, Height = 76 };
        side.Controls.Add(logo);
        string[] pages = { "ライブラリ", "ゲーム", "改造", "フォルダ道具" };
        for (int i = 0; i < pages.Length; i++)
        {
            int n = i;
            var b = SideBtn(pages[i], () => ShowPage(n));
            b.Top = 108 + i * 46; nav.Add(b); side.Controls.Add(b);
        }
        var foot = new Panel { Dock = DockStyle.Bottom, Height = 170, BackColor = Theme.Side };
        var actions = new[] {
            SideBtn("＋ ゲームを追加", AddDialog),
            SideBtn("貼り付けて追加", Paste),
            SideBtn("更新を確認", () => CheckUpdate(true)) };
        for (int i = 0; i < actions.Length; i++) { actions[i].Top = i * 46; actions[i].ForeColor = Theme.Dim; foot.Controls.Add(actions[i]); }
        var v = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version;
        foot.Controls.Add(new Label { Text = "ver " + v.Major + "." + v.Minor, Font = new Font("Yu Gothic UI", 8f), ForeColor = Theme.Dim, Left = 20, Top = 144, AutoSize = true });
        side.Controls.Add(foot);

        // 上の大きな表紙
        hero.Dock = DockStyle.Top;
        hero.Height = 290;
        hero.Paint += PaintHero;
        play = Flat("▶  プレイ", Theme.Play, Color.White, Launch);
        play.Font = new Font("Yu Gothic UI", 17f, FontStyle.Bold);
        play.SetBounds(30, 212, 220, 58);
        menuButton = Flat("設定", Color.FromArgb(52, 58, 84), Theme.Text, () => menu.Show(menuButton, new Point(0, menuButton.Height)));
        menuButton.SetBounds(262, 212, 84, 58);
        hero.Controls.Add(play);
        hero.Controls.Add(menuButton);
        menu.Items.Add("場所を開く", null, (s, e) => { if (selected != null) ShowFolder(); });
        menu.Items.Add("名前を変える", null, (s, e) => Rename());
        menu.Items.Add("ゲーム⇔改造", null, (s, e) => ToggleKind());
        menu.Items.Add("一覧から外す", null, (s, e) => Remove());

        grid.Dock = DockStyle.Fill;
        grid.AutoScroll = true;
        grid.Padding = new Padding(20, 12, 12, 12);

        // フォルダ道具のページ
        tools.Dock = DockStyle.Fill;
        tools.Controls.Add(new Label { Text = "フォルダ道具", Font = new Font("Yu Gothic UI", 18f, FontStyle.Bold), Left = 30, Top = 24, AutoSize = true });
        tools.Controls.Add(new Label { Text = "エクスプローラーでフォルダを開くと、ここで選べます(MODフォルダなど)", ForeColor = Theme.Dim, Left = 32, Top = 72, AutoSize = true });
        target.DropDownStyle = ComboBoxStyle.DropDownList;
        target.SetBounds(34, 108, 640, 30);
        tools.Controls.Add(target);
        pack = Flat("このフォルダを公開する", Theme.Gold, Theme.Side, PublishFolder);
        pack.SetBounds(34, 160, 300, 56);
        var unpack = Flat("zipを解凍して入れる", Theme.Play, Color.White, UnpackHere);
        unpack.SetBounds(350, 160, 300, 56);
        tools.Controls.Add(pack);
        tools.Controls.Add(unpack);
        sharePanel = new SharePanel(dir, () => target.SelectedItem as string);
        sharePanel.Location = new Point(34, 236);
        tools.Controls.Add(sharePanel);
        tools.AutoScroll = true;

        status.Dock = DockStyle.Bottom;
        status.Height = 28;
        status.ForeColor = Theme.Dim;
        status.TextAlign = ContentAlignment.MiddleLeft;
        status.Padding = new Padding(26, 0, 0, 0);
        status.Text = "ファイルをここにドラッグすると追加できます";

        Controls.Add(grid);
        Controls.Add(tools);
        Controls.Add(hero);
        Controls.Add(status);
        Controls.Add(side);

        foreach (Control c in new Control[] { this, grid, hero }) Droppable(c);
        KeyDown += (s, e) =>
        {
            if (e.Control && e.KeyCode == Keys.V) { Paste(); e.Handled = true; }
            else if (e.KeyCode == Keys.Enter && page < 3) { Launch(); e.Handled = true; }
        };
        Activated += (s, e) => FindFolders();
        Shown += (s, e) => CheckUpdate(false);

        // ランチャーを開いている間、Radmin VPN につながったら自動で公開する
        var dataDir = System.IO.Path.GetDirectoryName(dataFile);
        Share.Load(dataDir);
        int sharing = 0;
        var timer = new Timer { Interval = 5000 };
        EventHandler sync = (s, e) =>
        {
            try
            {
                int n = Share.Sync(dataDir);
                if (n != sharing) status.Text = n > 0 ? "Radmin VPNで公開中(" + n + "個)" : "公開を止めました";
                sharing = n;
            }
            catch (Exception ex) { status.Text = "公開できませんでした: " + ex.Message; }
        };
        timer.Tick += sync;
        Shown += (s, e) => { sync(s, e); timer.Start(); };

        Load_();
        ShowPage(0);
    }

    void Droppable(Control c)
    {
        c.AllowDrop = true;
        c.DragEnter += (s, e) => { if (e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effect = DragDropEffects.Copy; };
        c.DragDrop += (s, e) => AddMany((string[])e.Data.GetData(DataFormats.FileDrop));
    }

    Button Flat(string text, Color back, Color fore, Action act)
    {
        var b = new Button { Text = text, FlatStyle = FlatStyle.Flat, BackColor = back, ForeColor = fore, Cursor = Cursors.Hand, UseMnemonic = false, TabStop = false };
        b.FlatAppearance.BorderSize = 0;
        b.Click += (s, e) => act();
        return b;
    }

    Button SideBtn(string text, Action act)
    {
        var b = Flat(text, Theme.Side, Theme.Text, act);
        b.SetBounds(0, 0, 200, 44);
        b.TextAlign = ContentAlignment.MiddleLeft;
        b.Padding = new Padding(18, 0, 0, 0);
        b.Font = new Font("Yu Gothic UI", 11f, FontStyle.Bold);
        b.FlatAppearance.MouseOverBackColor = Theme.Panel;
        return b;
    }

    void ShowPage(int n)
    {
        page = n;
        for (int i = 0; i < nav.Count; i++) { nav[i].BackColor = i == n ? Theme.Panel : Theme.Side; nav[i].ForeColor = i == n ? Theme.Gold : Theme.Text; }
        hero.Visible = grid.Visible = n < 3;
        tools.Visible = n == 3;
        if (n == 3) sharePanel.Reload_();
        if (n < 3) Reload();
    }

    void Select_(Item i)
    {
        selected = i;
        foreach (Card c in grid.Controls.OfType<Card>()) { c.Picked = c.Item == i; c.Invalidate(); }
        play.Visible = menuButton.Visible = i != null;
        if (i != null)
        {
            play.Text = i.Kind == Mod ? "場所を開く" : "▶  プレイ";
            play.BackColor = i.Kind == Mod ? Color.FromArgb(214, 140, 30) : Theme.Play;
        }
        hero.Invalidate();
    }

    void PaintHero(object sender, PaintEventArgs e)
    {
        var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        var r = hero.ClientRectangle;
        if (r.Width < 10 || r.Height < 10) return;
        Theme.Cover(g, r, selected ?? new Item { Name = " ", Kind = Game }, 110f, true);
        using (var shade = new LinearGradientBrush(new Rectangle(0, 80, r.Width, r.Height - 79), Color.FromArgb(0, Theme.Back), Theme.Back, 90f))
            g.FillRectangle(shade, 0, 81, r.Width, r.Height - 81);
        using (var big = new Font("Yu Gothic UI", 30f, FontStyle.Bold))
        using (var small = new Font("Yu Gothic UI", 10f))
        {
            var title = selected != null ? selected.Name : "まだ何もありません";
            var flags = TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
            TextRenderer.DrawText(g, title, big, new Rectangle(27, 131, r.Width - 250, 60), Color.Black, flags);
            TextRenderer.DrawText(g, title, big, new Rectangle(24, 128, r.Width - 250, 60), Color.White, flags);
            TextRenderer.DrawText(g, selected != null ? selected.Kind + "　" + selected.Path : "「＋ ゲームを追加」か、ファイルをドラッグしてください",
                small, new Rectangle(30, 186, r.Width - 60, 22), Theme.Text, flags);
        }
    }

    // ランチャーに切り替えるたびに、開いているフォルダを調べ直す
    void FindFolders()
    {
        try
        {
            var found = Zip.OpenFolders();
            target.Items.Clear();
            foreach (var f in found) target.Items.Add(f);
            if (target.Items.Count > 0) target.SelectedIndex = 0;
        }
        catch { status.Text = "開いているフォルダを調べられませんでした"; }
    }

    static bool IsUrl(string p) { return p.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || p.StartsWith("https://", StringComparison.OrdinalIgnoreCase); }

    void AddMany(IEnumerable<string> paths)
    {
        int n = 0;
        foreach (var raw in paths)
        {
            var p = raw.Trim().Trim('"');
            bool url = IsUrl(p);
            if (!url && !File.Exists(p) && !Directory.Exists(p)) continue;
            if (items.Any(i => i.Path == p)) continue;
            var ext = url ? "" : System.IO.Path.GetExtension(p).ToLowerInvariant();
            bool game = url || new[] { ".exe", ".html", ".htm", ".lnk", ".url", ".bat" }.Contains(ext);
            var name = url ? p : System.IO.Path.GetFileNameWithoutExtension(p);
            items.Add(new Item { Name = name, Kind = game ? Game : Mod, Path = p });
            n++;
        }
        Save();
        if (n > 0) ShowPage(0);
        Reload();
        status.Text = n > 0 ? n + "件を追加しました" : "追加できるものがありませんでした(登録済みの可能性があります)";
    }

    void AddDialog()
    {
        using (var d = new OpenFileDialog { Multiselect = true, Title = "追加するファイル" })
            if (d.ShowDialog(this) == DialogResult.OK) AddMany(d.FileNames);
    }

    void Paste()
    {
        if (Clipboard.ContainsFileDropList()) { AddMany(Clipboard.GetFileDropList().Cast<string>()); return; }
        if (Clipboard.ContainsText()) { AddMany(Clipboard.GetText().Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)); return; }
        status.Text = "貼り付けられるファイルやアドレスがありません";
    }

    string Target()
    {
        var t = target.SelectedItem as string;
        if (t == null) MessageBox.Show(this, "先にエクスプローラーで対象のフォルダを開いてください", Text);
        return t;
    }

    // 選んだフォルダを圧縮して、そのまま公開一覧に入れる
    void PublishFolder()
    {
        var folder = Target(); if (folder == null) return;
        var name = System.IO.Path.GetFileName(folder.TrimEnd('\\', '/'));
        if (name.Length == 0) { MessageBox.Show(this, "ドライブ全体は公開できません。フォルダを選んでください", Text); return; }
        if (MessageBox.Show(this, "次のフォルダの中身を全部、同じRadmin VPNの人に公開します\n" + folder, Text, MessageBoxButtons.OKCancel) != DialogResult.OK) return;
        var dir = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(dataFile), "public");
        var zip = System.IO.Path.Combine(dir, name + ".zip");
        var temp = zip + ".new";
        var work = new System.ComponentModel.BackgroundWorker();
        work.DoWork += (s, e) =>
        {
            Directory.CreateDirectory(dir);
            File.Delete(temp);
            e.Result = Zip.Pack(folder, temp);
            File.Delete(zip);
            File.Move(temp, zip);
        };
        work.RunWorkerCompleted += (s, e) =>
        {
            pack.Enabled = true;
            try
            {
                if (e.Error != null) throw e.Error;
                sharePanel.Publish(zip);
                status.Text = Share.Running ? name + ".zip を公開しました(" + e.Result + "個)"
                    : name + ".zip を用意しました。Radmin VPNに接続すると公開されます";
            }
            catch (Exception ex) { status.Text = "公開できませんでした"; MessageBox.Show(this, "公開できませんでした\n" + ex.Message, Text); }
        };
        pack.Enabled = false;
        status.Text = "圧縮しています…";
        work.RunWorkerAsync();
    }

    void UnpackHere()
    {
        var folder = Target(); if (folder == null) return;
        var item = Selected();
        string zip = item != null && item.Path.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) && File.Exists(item.Path) ? item.Path : null;
        if (zip == null)
            using (var d = new OpenFileDialog { Filter = "zip|*.zip", Title = "解凍するzip" })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                zip = d.FileName;
            }
        var answer = MessageBox.Show(this, System.IO.Path.GetFileName(zip) + " を次の場所に解凍します\n" + folder +
            "\n\n今あるMOD(.jar)を別のフォルダによけますか?\n「はい」よけてから入れる\n「いいえ」そのまま追加する",
            Text, MessageBoxButtons.YesNoCancel);
        if (answer == DialogResult.Cancel) return;
        try
        {
            int n = Zip.Unpack(zip, folder, answer == DialogResult.Yes);
            status.Text = n + "個を解凍して入れました(元のファイルは _backup_ フォルダにあります)";
        }
        catch (Exception ex) { MessageBox.Show(this, "解凍できませんでした\n" + ex.Message, Text); }
    }

    void CheckUpdate(bool manual)
    {
        var exe = Application.ExecutablePath;
        var gameDir = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(dataFile), "games");
        try { File.Delete(exe + ".old"); } catch { }
        var work = new System.ComponentModel.BackgroundWorker();
        work.DoWork += (s, e) => e.Result = Updater.Check(exe, gameDir);
        work.RunWorkerCompleted += (s, e) =>
        {
            if (e.Error != null) { if (manual) MessageBox.Show(this, "更新を確認できませんでした\n" + e.Error.Message, Text); return; }
            var found = (List<Updater.Entry>)e.Result;
            if (found.Count == 0) { if (manual) status.Text = "最新の状態です"; return; }
            var names = string.Join("\n", found.Select(x => x.Name).ToArray());
            if (MessageBox.Show(this, "新しい版があります\n" + names + "\n\n更新しますか?", Text, MessageBoxButtons.YesNo) != DialogResult.Yes) return;
            try
            {
                foreach (var f in found)
                {
                    Updater.Apply(f);
                    if (f.Name != "MyLauncher.exe") AddMany(new[] { f.LocalPath });
                }
                status.Text = "更新しました";
                if (found.Any(x => x.Name == "MyLauncher.exe"))
                {
                    Share.Stop();
                    Process.Start(exe);
                    Application.Exit();
                }
            }
            catch (Exception ex) { MessageBox.Show(this, "更新できませんでした\n" + ex.Message, Text); }
        };
        work.RunWorkerAsync();
    }

    void Launch()
    {
        var i = Selected(); if (i == null) return;
        // 改造ファイルは実行せず、場所を開く
        if (i.Kind == Mod) { ShowFolder(); return; }
        try
        {
            var info = new ProcessStartInfo(i.Path) { UseShellExecute = true };
            if (File.Exists(i.Path)) info.WorkingDirectory = System.IO.Path.GetDirectoryName(i.Path);
            Process.Start(info);
            status.Text = i.Name + " を起動しました";
        }
        catch (Exception ex) { MessageBox.Show(this, "起動できませんでした\n" + ex.Message, Text); }
    }

    void ShowFolder()
    {
        var i = Selected(); if (i == null) return;
        if (IsUrl(i.Path)) { status.Text = "これはインターネットのアドレスです"; return; }
        if (Directory.Exists(i.Path)) Process.Start("explorer.exe", "\"" + i.Path + "\"");
        else if (File.Exists(i.Path)) Process.Start("explorer.exe", "/select,\"" + i.Path + "\"");
        else status.Text = "ファイルが見つかりません。移動か削除されています";
    }

    void Rename()
    {
        var i = Selected(); if (i == null) return;
        using (var f = new Form { Text = "名前を変える", ClientSize = new Size(360, 90), StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false, Font = Font })
        {
            var box = new TextBox { Text = i.Name, Left = 12, Top = 12, Width = 336 };
            var ok = new Button { Text = "決定", Left = 260, Top = 50, Width = 88, DialogResult = DialogResult.OK };
            f.Controls.Add(box); f.Controls.Add(ok); f.AcceptButton = ok;
            if (f.ShowDialog(this) == DialogResult.OK && box.Text.Trim().Length > 0) { i.Name = box.Text.Trim().Replace("\t", " "); Save(); Reload(); }
        }
    }

    void ToggleKind() { var i = Selected(); if (i == null) return; i.Kind = i.Kind == Game ? Mod : Game; Save(); Reload(); }

    void Remove()
    {
        var i = Selected(); if (i == null) return;
        if (MessageBox.Show(this, "「" + i.Name + "」を一覧から外しますか?\n(ファイルは消えません)", Text, MessageBoxButtons.YesNo) != DialogResult.Yes) return;
        items.Remove(i); Save(); Reload();
    }

    void Reload()
    {
        var old = grid.Controls.OfType<Control>().ToArray();
        grid.Controls.Clear();
        foreach (var c in old) c.Dispose();
        foreach (var i in items)
        {
            if (page == 1 && i.Kind != Game || page == 2 && i.Kind != Mod) continue;
            var card = new Card { Item = i };
            card.MouseDown += (s, e) =>
            {
                Select_(card.Item);
                if (e.Button == MouseButtons.Right) menu.Show(card, e.Location);
            };
            card.DoubleClick += (s, e) => Launch();
            Droppable(card);
            grid.Controls.Add(card);
        }
        var shown = grid.Controls.OfType<Card>().Select(c => c.Item).ToList();
        Select_(shown.Contains(selected) ? selected : shown.FirstOrDefault());
    }

    Item Selected() { return selected; }

    void Load_()
    {
        if (!File.Exists(dataFile)) return;
        foreach (var line in File.ReadAllLines(dataFile, Encoding.UTF8))
        {
            var a = line.Split('\t');
            if (a.Length == 3) items.Add(new Item { Name = a[0], Kind = a[1], Path = a[2] });
        }
    }

    void Save() { File.WriteAllLines(dataFile, items.Select(i => i.Name + "\t" + i.Kind + "\t" + i.Path).ToArray(), Encoding.UTF8); }

    [STAThread]
    static void Main(string[] args)
    {
        Application.EnableVisualStyles();
        var f = new Launcher();
        if (args.Length > 0) f.AddMany(args);
        Application.Run(f);
    }
}
