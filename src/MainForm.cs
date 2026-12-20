using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace C2Hex
{
    /// <summary>c2hex 图形界面：选择 C 源文件与选项，调用 SDCC 生成 Intel HEX。</summary>
    public class MainForm : Form
    {
        private TextBox txtOutput;
        private TextBox txtCodeSize;
        private TextBox txtCodeLoc;
        private TextBox txtIramSize;
        private TextBox txtXramSize;
        private TextBox txtExtra;
        private TextBox txtInclude;
        private ComboBox cmbDevice;
        private ComboBox cmbModel;
        private ComboBox cmbOpt;
        private CheckBox chkBin;
        private CheckBox chkKeil;
        private CheckBox chkStackAuto;
        private Button btnAdd;
        private Button btnRemove;
        private Button btnOutput;
        private Button btnBuild;
        private Button btnOpenOut;
        private Button btnOpenLog;
        private Button btnClearLog;
        private TextBox txtLog;
        private Label lblStatus;
        private GroupBox grpFiles;
        private GroupBox grpOptions;
        private GroupBox grpLog;
        private ListBox lstSources;

        public MainForm(string[] args)
        {
            Text = "c2hex - 8051 C 转 Intel HEX";
            StartPosition = FormStartPosition.CenterScreen;
            Font = new Font("Microsoft YaHei UI", 9F);
            MinimumSize = new Size(820, 640);
            ClientSize = new Size(900, 720);
            AllowDrop = true;
            DragEnter += OnDragEnter;
            DragDrop += OnDragDrop;

            BuildUi();

            if (args != null)
            {
                foreach (string a in args)
                {
                    if (a.EndsWith(".c", StringComparison.OrdinalIgnoreCase) && File.Exists(a)) AddSourceToList(Path.GetFullPath(a));
                }
                if (lstSources.Items.Count > 0) txtOutput.Text = Path.ChangeExtension(lstSources.Items[0].ToString(), ".hex");
            }
        }

        private void BuildUi()
        {
            // ---- 源文件 ----
            grpFiles = new GroupBox();
            grpFiles.Text = "1. C 源文件（可添加多个，按顺序调用 SDCC 编译再链接）";
            grpFiles.SetBounds(12, 12, ClientSize.Width - 24, 152);
            grpFiles.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            Controls.Add(grpFiles);

            lstSources = new ListBox();
            lstSources.SetBounds(10, 24, ClientSize.Width - 180, 116);
            lstSources.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom;
            lstSources.HorizontalScrollbar = true;
            lstSources.AllowDrop = true;
            lstSources.DragEnter += OnDragEnter;
            lstSources.DragDrop += OnDragDrop;
            lstSources.DoubleClick += delegate { EditSelectedSource(); };
            grpFiles.Controls.Add(lstSources);

            btnAdd = new Button();
            btnAdd.Text = "添加 .c ...";
            btnAdd.SetBounds(ClientSize.Width - 156, 22, 140, 32);
            btnAdd.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnAdd.Click += delegate { AddSourceFiles(); };
            grpFiles.Controls.Add(btnAdd);

            btnRemove = new Button();
            btnRemove.Text = "移除选中";
            btnRemove.SetBounds(ClientSize.Width - 156, 60, 140, 32);
            btnRemove.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnRemove.Click += delegate
            {
                while (lstSources.SelectedIndices.Count > 0)
                {
                    lstSources.Items.RemoveAt(lstSources.SelectedIndices[0]);
                }
                UpdateDefaultOutput();
            };
            grpFiles.Controls.Add(btnRemove);

            // ---- 输出文件 ----
            Label lblOut = new Label();
            lblOut.Text = "输出 HEX:";
            lblOut.SetBounds(12, 178, 70, 22);
            Controls.Add(lblOut);

            txtOutput = new TextBox();
            txtOutput.SetBounds(90, 174, ClientSize.Width - 180, 24);
            txtOutput.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            Controls.Add(txtOutput);

            btnOutput = new Button();
            btnOutput.Text = "选择...";
            btnOutput.SetBounds(ClientSize.Width - 82, 172, 64, 28);
            btnOutput.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnOutput.Click += delegate
            {
                SaveFileDialog dlg = new SaveFileDialog();
                dlg.Title = "保存 HEX 文件";
                dlg.Filter = "Intel HEX 文件 (*.hex)|*.hex|所有文件 (*.*)|*.*";
                dlg.DefaultExt = "hex";
                if (txtOutput.Text.Trim().Length > 0) dlg.FileName = Path.GetFileName(txtOutput.Text.Trim());
                if (dlg.ShowDialog(this) == DialogResult.OK) txtOutput.Text = dlg.FileName;
            };
            Controls.Add(btnOutput);

            // ---- 选项 ----
            grpOptions = new GroupBox();
            grpOptions.Text = "2. 编译选项";
            grpOptions.SetBounds(12, 212, ClientSize.Width - 24, 230);
            grpOptions.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            Controls.Add(grpOptions);

            Label l1 = new Label(); l1.Text = "器件头文件 (--include):"; l1.SetBounds(12, 28, 136, 22);
            grpOptions.Controls.Add(l1);
            cmbDevice = new ComboBox();
            cmbDevice.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbDevice.Items.AddRange(new object[]
            {
                "8051.h", "8052.h", "stc89.h", "stc12.h", "at89x52.h", "at89x51.h", "at89s8253.h", "AT89S8252.h"
            });
            cmbDevice.SelectedIndex = 0;
            cmbDevice.SetBounds(154, 24, 170, 24);
            grpOptions.Controls.Add(cmbDevice);

            Label l2 = new Label(); l2.Text = "存储模式 (--model):"; l2.SetBounds(344, 28, 120, 22);
            grpOptions.Controls.Add(l2);
            cmbModel = new ComboBox();
            cmbModel.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbModel.Items.AddRange(new object[] { "small", "medium", "large", "huge" });
            cmbModel.SelectedIndex = 0;
            cmbModel.SetBounds(466, 24, 110, 24);
            grpOptions.Controls.Add(cmbModel);

            Label l3 = new Label(); l3.Text = "优化:"; l3.SetBounds(600, 28, 44, 22);
            grpOptions.Controls.Add(l3);
            cmbOpt = new ComboBox();
            cmbOpt.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbOpt.Items.AddRange(new object[] { "size（体积优先）", "speed（速度优先）", "不优化" });
            cmbOpt.SelectedIndex = 0;
            cmbOpt.SetBounds(646, 24, 160, 24);
            grpOptions.Controls.Add(cmbOpt);

            int row2 = 66;
            AddLabeledText(grpOptions, "Flash 大小 (--code-size):", 12, row2, 168, 70, out txtCodeSize, "8192");
            AddLabeledText(grpOptions, "代码起始 (--code-loc):", 266, row2, 156, 70, out txtCodeLoc, "0");
            AddLabeledText(grpOptions, "IRAM 大小:", 506, row2, 86, 70, out txtIramSize, "128");

            int row3 = 104;
            AddLabeledText(grpOptions, "XRAM 大小:", 12, row3, 86, 70, out txtXramSize, "");
            Label lx = new Label(); lx.Text = "空=默认(65536)，无 xdata 可填 0"; lx.SetBounds(176, row3 + 3, 230, 22); lx.ForeColor = Color.DimGray;
            grpOptions.Controls.Add(lx);
            AddLabeledText(grpOptions, "附加头文件目录 (-I):", 420, row3, 150, 160, out txtInclude, "");

            Label l4 = new Label(); l4.Text = "SDCC 附加参数:"; l4.SetBounds(12, 142, 120, 22);
            grpOptions.Controls.Add(l4);
            txtExtra = new TextBox();
            txtExtra.SetBounds(134, 138, 330, 24);
            grpOptions.Controls.Add(txtExtra);

            chkBin = new CheckBox();
            chkBin.Text = "同时生成 .bin";
            chkBin.SetBounds(490, 138, 130, 24);
            grpOptions.Controls.Add(chkBin);

            chkKeil = new CheckBox();
            chkKeil.Text = "兼容 Keil C51 语法（sfr/sbit/bit/xdata/interrupt/using/_at_ 等）";
            chkKeil.Checked = true;
            chkKeil.SetBounds(12, 170, 540, 24);
            grpOptions.Controls.Add(chkKeil);

            chkStackAuto = new CheckBox();
            chkStackAuto.Text = "自动变量放栈（--stack-auto）";
            chkStackAuto.SetBounds(12, 196, 240, 24);
            grpOptions.Controls.Add(chkStackAuto);

            btnBuild = new Button();
            btnBuild.Text = "开始编译 → 生成 HEX";
            btnBuild.Font = new Font("Microsoft YaHei UI", 10F, FontStyle.Bold);
            btnBuild.SetBounds(ClientSize.Width - 360, 444, 180, 38);
            btnBuild.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnBuild.Click += delegate { StartBuild(); };
            Controls.Add(btnBuild);

            btnOpenOut = new Button();
            btnOpenOut.Text = "打开输出目录";
            btnOpenOut.SetBounds(ClientSize.Width - 170, 444, 140, 38);
            btnOpenOut.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnOpenOut.Click += delegate
            {
                string p = txtOutput.Text.Trim();
                if (p.Length == 0) return;
                try
                {
                    string dir = Path.GetDirectoryName(Path.GetFullPath(p));
                    if (Directory.Exists(dir)) System.Diagnostics.Process.Start("explorer.exe", "\"" + dir + "\"");
                }
                catch (Exception ex) { MessageBox.Show(this, ex.Message); }
            };
            Controls.Add(btnOpenOut);

            lblStatus = new Label();
            lblStatus.Text = "就绪";
            lblStatus.SetBounds(14, 454, ClientSize.Width - 380, 22);
            lblStatus.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            Controls.Add(lblStatus);

            // ---- 日志 ----
            grpLog = new GroupBox();
            grpLog.Text = "3. 编译日志";
            grpLog.SetBounds(12, 492, ClientSize.Width - 24, 210);
            grpLog.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            Controls.Add(grpLog);

            txtLog = new TextBox();
            txtLog.Multiline = true;
            txtLog.ReadOnly = true;
            txtLog.ScrollBars = ScrollBars.Both;
            txtLog.WordWrap = false;
            txtLog.Font = new Font("Consolas", 9F);
            txtLog.SetBounds(10, 22, ClientSize.Width - 150, 176);
            txtLog.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            grpLog.Controls.Add(txtLog);

            btnClearLog = new Button();
            btnClearLog.Text = "清空日志";
            btnClearLog.SetBounds(ClientSize.Width - 132, 22, 118, 30);
            btnClearLog.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnClearLog.Click += delegate { txtLog.Clear(); };
            grpLog.Controls.Add(btnClearLog);

            btnOpenLog = new Button();
            btnOpenLog.Text = "保存日志...";
            btnOpenLog.SetBounds(ClientSize.Width - 132, 60, 118, 30);
            btnOpenLog.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnOpenLog.Click += delegate { SaveLog(); };
            grpLog.Controls.Add(btnOpenLog);
        }

        private void AddLabeledText(Control parent, string label, int x, int y, int labelWidth, int textWidth, out TextBox box, string defaultValue)
        {
            Label l = new Label();
            l.Text = label;
            l.SetBounds(x, y + 3, labelWidth, 22);
            parent.Controls.Add(l);

            TextBox t = new TextBox();
            t.SetBounds(x + labelWidth + 4, y, textWidth, 24);
            t.Text = defaultValue;
            parent.Controls.Add(t);
            box = t;
        }

        private void OnDragEnter(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effect = DragDropEffects.Copy;
            else e.Effect = DragDropEffects.None;
        }

        private void OnDragDrop(object sender, DragEventArgs e)
        {
            try
            {
                string[] files = (string[])e.Data.GetData(DataFormats.FileDrop);
                if (files == null) return;
                foreach (string f in files)
                {
                    if (Directory.Exists(f))
                    {
                        foreach (string c in Directory.GetFiles(f, "*.c")) AddSourceToList(c);
                    }
                    else if (f.EndsWith(".c", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".h", StringComparison.OrdinalIgnoreCase))
                    {
                        if (f.EndsWith(".c", StringComparison.OrdinalIgnoreCase)) AddSourceToList(f);
                        else txtInclude.Text = Path.GetDirectoryName(f);
                    }
                }
                UpdateDefaultOutput();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "拖入失败: " + ex.Message);
            }
        }

        private void AddSourceFiles()
        {
            OpenFileDialog dlg = new OpenFileDialog();
            dlg.Title = "选择 C 源文件";
            dlg.Filter = "C 源文件 (*.c)|*.c|所有文件 (*.*)|*.*";
            dlg.Multiselect = true;
            if (dlg.ShowDialog(this) != DialogResult.OK) return;
            foreach (string f in dlg.FileNames) AddSourceToList(f);
            UpdateDefaultOutput();
        }

        private void AddSourceToList(string path)
        {
            for (int i = 0; i < lstSources.Items.Count; i++)
            {
                if (string.Equals(lstSources.Items[i].ToString(), path, StringComparison.OrdinalIgnoreCase)) return;
            }
            lstSources.Items.Add(path);
        }

        private void UpdateDefaultOutput()
        {
            if (lstSources.Items.Count == 0) return;
            string cur = txtOutput.Text.Trim();
            if (cur.Length > 0 && !string.Equals(Path.GetFileName(cur), Path.GetFileName(Path.ChangeExtension(lstSources.Items[0].ToString(), ".hex")), StringComparison.OrdinalIgnoreCase))
            {
                // 保留用户已改过的输出名
                return;
            }
            txtOutput.Text = Path.ChangeExtension(lstSources.Items[0].ToString(), ".hex");
        }

        private void EditSelectedSource()
        {
            if (lstSources.SelectedIndex < 0) return;
            try
            {
                System.Diagnostics.Process.Start("notepad.exe", "\"" + lstSources.Items[lstSources.SelectedIndex] + "\"");
            }
            catch { }
        }

        private BuildOptions CollectOptions(List<string> sources, out string error)
        {
            error = null;
            BuildOptions opt = new BuildOptions();
            opt.SourceFiles = sources;
            opt.OutputPath = txtOutput.Text.Trim();
            opt.DeviceHeader = cmbDevice.Text;
            opt.MemoryModel = cmbModel.Text;
            opt.CodeSize = txtCodeSize.Text.Trim();
            opt.CodeLoc = txtCodeLoc.Text.Trim();
            opt.IramSize = txtIramSize.Text.Trim();
            opt.XramSize = txtXramSize.Text.Trim();
            opt.ExtraArgs = txtExtra.Text;
            opt.GenerateBin = chkBin.Checked;
            opt.KeilCompat = chkKeil.Checked;
            opt.StackAuto = chkStackAuto.Checked;
            string o = cmbOpt.SelectedIndex == 1 ? "speed" : (cmbOpt.SelectedIndex == 2 ? "" : "size");
            opt.Optimize = o;
            if (txtInclude.Text.Trim().Length > 0)
            {
                foreach (string d in txtInclude.Text.Split(';'))
                {
                    string t = d.Trim().Trim('"');
                    if (t.Length > 0) opt.IncludeDirs.Add(t);
                }
            }
            if (sources.Count == 0) { error = "请先添加 .c 源文件。"; return null; }
            if (opt.OutputPath.Length == 0) { error = "请指定输出 HEX 文件。"; return null; }
            return opt;
        }

        private void StartBuild()
        {
            List<string> sources = new List<string>();
            foreach (object item in lstSources.Items) sources.Add(item.ToString());

            string error;
            BuildOptions opt = CollectOptions(sources, out error);
            if (opt == null)
            {
                MessageBox.Show(this, error, "c2hex", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            btnBuild.Enabled = false;
            lblStatus.Text = "正在编译...";
            txtLog.AppendText("========== " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " 开始编译 ==========" + Environment.NewLine);

            Task<BuildResult> task = Task.Factory.StartNew(delegate
            {
                Builder b = new Builder();
                return b.Build(opt);
            });

            task.ContinueWith(delegate(Task<BuildResult> t)
            {
                if (IsDisposed) return;
                BeginInvoke((Action)delegate
                {
                    btnBuild.Enabled = true;
                    if (t.IsFaulted)
                    {
                        lblStatus.Text = "内部错误";
                        txtLog.AppendText("内部错误: " + t.Exception.Message + Environment.NewLine);
                        return;
                    }
                    BuildResult r = t.Result;
                    if (r.Log.Length > 0) txtLog.AppendText(r.Log + Environment.NewLine);
                    if (r.Status == BuildStatus.Success)
                    {
                        lblStatus.Text = "编译成功: " + Path.GetFileName(r.HexPath);
                        lblStatus.ForeColor = Color.DarkGreen;
                        txtLog.AppendText("成功 -> " + r.HexPath + Environment.NewLine);
                        txtLog.AppendText("----------------------------------------" + Environment.NewLine + Environment.NewLine);
                        txtLog.SelectionStart = txtLog.TextLength;
                        txtLog.ScrollToCaret();
                        DialogResult dr = MessageBox.Show(this,
                            "编译成功！\r\n\r\nHEX: " + r.HexPath +
                            (r.BinPath.Length > 0 ? "\r\nBIN: " + r.BinPath : "") +
                            (r.MemorySummary.Length > 0 ? "\r\n\r\n" + r.MemorySummary : "") +
                            "\r\n\r\n是否打开输出目录？",
                            "c2hex", MessageBoxButtons.YesNo, MessageBoxIcon.Information);
                        if (dr == DialogResult.Yes)
                        {
                            try
                            {
                                string dir = Path.GetDirectoryName(r.HexPath);
                                System.Diagnostics.Process.Start("explorer.exe", "\"" + dir + "\"");
                            }
                            catch { }
                        }
                    }
                    else
                    {
                        lblStatus.Text = "编译失败";
                        lblStatus.ForeColor = Color.Firebrick;
                        txtLog.AppendText("失败: " + r.Message + Environment.NewLine);
                        txtLog.AppendText("----------------------------------------" + Environment.NewLine + Environment.NewLine);
                        txtLog.SelectionStart = txtLog.TextLength;
                        txtLog.ScrollToCaret();
                        MessageBox.Show(this, r.Message, "编译失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                });
            });
        }

        private void SaveLog()
        {
            SaveFileDialog dlg = new SaveFileDialog();
            dlg.Title = "保存编译日志";
            dlg.Filter = "文本文件 (*.txt)|*.txt";
            dlg.FileName = "c2hex_log.txt";
            if (dlg.ShowDialog(this) != DialogResult.OK) return;
            try { File.WriteAllText(dlg.FileName, txtLog.Text, new UTF8Encoding(true)); }
            catch (Exception ex) { MessageBox.Show(this, ex.Message); }
        }
    }
}
