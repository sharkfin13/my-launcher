using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

class Item { public string Name, Kind, Path; }

class Launcher : Form
{
    const string Game = "ゲーム", Mod = "改造";
    readonly List<Item> items = new List<Item>();
    readonly ListView list = new ListView();
    readonly ComboBox filter = new ComboBox();
    readonly Label status = new Label();
    readonly ComboBox target = new ComboBox();
    readonly string dataFile;

    Launcher()
    {
        var dir = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MyLauncher");
        Directory.CreateDirectory(dir);
        dataFile = System.IO.Path.Combine(dir, "list.txt");

        Text = "マイランチャー";
        ClientSize = new Size(900, 520);
        MinimumSize = new Size(900, 420);
        Font = new Font("Yu Gothic UI", 10f);
        BackColor = Color.FromArgb(24, 28, 44);
        ForeColor = Color.FromArgb(240, 230, 200);
        AllowDrop = true;
        KeyPreview = true;

        var top = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 46, Padding = new Padding(6) };
        filter.DropDownStyle = ComboBoxStyle.DropDownList;
        filter.Items.AddRange(new object[] { "すべて", Game, Mod });
        filter.SelectedIndex = 0;
        filter.Width = 100;
        filter.SelectedIndexChanged += (s, e) => Reload();
        top.Controls.Add(filter);
        top.Controls.Add(Btn("ファイル追加", AddDialog));
        top.Controls.Add(Btn("貼り付け", Paste));

        var bottom = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 46, Padding = new Padding(6) };
        bottom.Controls.Add(Btn("起動 / 開く", Launch));
        bottom.Controls.Add(Btn("場所を開く", ShowFolder));
        bottom.Controls.Add(Btn("名前を変える", Rename));
        bottom.Controls.Add(Btn("ゲーム⇔改造", ToggleKind));
        bottom.Controls.Add(Btn("一覧から外す", Remove));

        var folderBar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 46, Padding = new Padding(6) };
        folderBar.Controls.Add(new Label { Text = "開いているフォルダ", AutoSize = true, Margin = new Padding(3, 9, 3, 0) });
        target.DropDownStyle = ComboBoxStyle.DropDownList;
        target.Width = 420;
        folderBar.Controls.Add(target);
        folderBar.Controls.Add(Btn("圧縮する", PackFolder));
        folderBar.Controls.Add(Btn("zipを解凍して入れる", UnpackHere));
        top.Controls.Add(Btn("Radmin VPNで共有", () => {
            using (var f = new ShareForm(System.IO.Path.GetDirectoryName(dataFile), target.SelectedItem as string, Font)) f.ShowDialog(this);
        }));
        Activated += (s, e) => FindFolders();

        status.Dock = DockStyle.Bottom;
        status.Height = 24;
        status.Text = "ここにファイルをドラッグ、または Ctrl+V で貼り付け";

        list.Dock = DockStyle.Fill;
        list.View = View.Details;
        list.FullRowSelect = true;
        list.MultiSelect = false;
        list.HideSelection = false;
        list.BackColor = Color.FromArgb(34, 40, 62);
        list.ForeColor = ForeColor;
        list.Columns.Add("名前", 240);
        list.Columns.Add("種類", 80);
        list.Columns.Add("場所", 470);
        list.AllowDrop = true;
        list.DoubleClick += (s, e) => Launch();

        Controls.Add(list);
        Controls.Add(folderBar);
        Controls.Add(top);
        Controls.Add(status);
        Controls.Add(bottom);

        foreach (Control c in new Control[] { this, list })
        {
            c.DragEnter += (s, e) => { if (e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effect = DragDropEffects.Copy; };
            c.DragDrop += (s, e) => AddMany((string[])e.Data.GetData(DataFormats.FileDrop));
        }
        KeyDown += (s, e) =>
        {
            if (e.Control && e.KeyCode == Keys.V) { Paste(); e.Handled = true; }
            else if (e.KeyCode == Keys.Enter) { Launch(); e.Handled = true; }
        };

        top.Controls.Add(Btn("更新を確認", () => CheckUpdate(true)));
        Shown += (s, e) => CheckUpdate(false);

        Load_();
        Reload();
    }

    Button Btn(string text, Action act)
    {
        var b = new Button { Text = text, AutoSize = true, Height = 32, FlatStyle = FlatStyle.Flat,
            BackColor = Color.FromArgb(255, 216, 102), ForeColor = Color.FromArgb(25, 26, 42) };
        b.Click += (s, e) => act();
        return b;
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
        filter.SelectedIndex = 0;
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

    string Target()
    {
        var t = target.SelectedItem as string;
        if (t == null) MessageBox.Show(this, "先にエクスプローラーで対象のフォルダを開いてください", Text);
        return t;
    }

    void PackFolder()
    {
        var folder = Target(); if (folder == null) return;
        var name = System.IO.Path.GetFileName(folder.TrimEnd('\\', '/'));
        using (var d = new SaveFileDialog { Filter = "zip|*.zip", Title = "圧縮ファイルの保存先",
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
            FileName = name + "_" + DateTime.Now.ToString("yyyyMMdd_HHmm") + ".zip" })
        {
            if (d.ShowDialog(this) != DialogResult.OK) return;
            try
            {
                if (File.Exists(d.FileName)) File.Delete(d.FileName);
                int n = Zip.Pack(folder, d.FileName);
                status.Text = n + "個を圧縮しました";
                Process.Start("explorer.exe", "/select,\"" + d.FileName + "\"");
            }
            catch (Exception ex) { MessageBox.Show(this, "圧縮できませんでした\n" + ex.Message, Text); }
        }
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

    Item Selected() { return list.SelectedItems.Count > 0 ? (Item)list.SelectedItems[0].Tag : null; }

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
        list.Items.Clear();
        foreach (var i in items)
        {
            if (filter.SelectedIndex > 0 && i.Kind != (string)filter.SelectedItem) continue;
            list.Items.Add(new ListViewItem(new[] { i.Name, i.Kind, i.Path }) { Tag = i });
        }
    }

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
