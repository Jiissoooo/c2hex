using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Arm2Hex
{
    /// <summary>arm2hex 图形界面：选择 C 源文件与 Cortex-M 选项，调用 arm-none-eabi-gcc 生成 Intel HEX。</summary>
    public class MainForm : Form
    {
        private TextBox txtOutput;
        private TextBox txtFlashOrigin;
        private TextBox txtFlashSize;
        private TextBox txtRamOrigin;
        private TextBox txtRamSize;
        private TextBox txtStackSize;
        private TextBox txtHeapSize;
        private TextBox txtDefine;
        private TextBox txtHeader;
        private TextBox txtExtra;
        private TextBox txtInclude;
        private TextBox txtTool;
        private ComboBox cmbDevice;
        private ComboBox cmbCpu;
        private ComboBox cmbFpu;
        private ComboBox cmbFloatAbi;
        private ComboBox cmbOpt;
        private ComboBox cmbStd;
        private CheckBox chkBin;
        private CheckBox chkLst;
        private CheckBox chkMap;
        private CheckBox chkAutoStartup;
        private CheckBox chkAutoLd;
        private Button btnAdd;
        private Button btnRemove;
        private Button btnEdit;
        private Button btnOutput;
        private Button btnBuild;
        private Button btnOpenOut;
        private Button btnOpenLog;
        private Button btnClearLog;
        private Button btnToolBrowse;
        private Button btnOpenToolDir;
        private TextBox txtLog;
        private Label lblStatus;
        private Label lblToolVersion;
        private GroupBox grpFiles;
        private GroupBox grpOptions;
        private GroupBox grpLog;
        private ListBox lstSources;
        private string lastAutoOutput = "";
        private bool updatingDevice = false;

        private const int W = 1080;
        private const int H = 800;

        public MainForm(string[] args)
        {
            Text = "arm2hex - ARM Cortex-M C 转 Intel HEX（arm-none-eabi-gcc）";
            StartPosition = FormStartPosition.CenterScreen;
            Font = new Font("Microsoft YaHei UI", 9F);
            MinimumSize = new Size(1020, 720);
            ClientSize = new Size(W, H);
            AllowDrop = true;
            DragEnter += OnDragEnter;
            DragDrop += OnDragDrop;

            BuildUi();
            ApplyDevicePreset(cmbDevice.SelectedIndex);

            if (args != null)
            {
                foreach (string a in args)
                {
                    if ((a.EndsWith(".c", StringComparison.OrdinalIgnoreCase) || a.EndsWith(".s", StringComparison.OrdinalIgnoreCase)) && File.Exists(a))
                    {
                        AddSourceToList(Path.GetFullPath(a));
                        AutoSelectDevice(a);
                    }
                }
                if (lstSources.Items.Count > 0) UpdateDefaultOutput(true);
            }

            Shown += delegate { DetectToolchainAsync(); };
        }

        private void BuildUi()
        {
            // ---- 1. 源文件 ----
            grpFiles = new GroupBox();
            grpFiles.Text = "1. C / 汇编源文件（可添加多个一起编译再链接）";
            grpFiles.SetBounds(12, 10, W - 24, 148);
            grpFiles.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            Controls.Add(grpFiles);

            lstSources = new ListBox();
            lstSources.SetBounds(10, 24, grpFiles.Width - 172, 114);
            lstSources.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom;
            lstSources.HorizontalScrollbar = true;
            lstSources.AllowDrop = true;
            lstSources.DragEnter += OnDragEnter;
            lstSources.DragDrop += OnDragDrop;
            lstSources.DoubleClick += delegate { EditSelectedSource(); };
            grpFiles.Controls.Add(lstSources);

            btnAdd = new Button();
            btnAdd.Text = "添加 .c / .s ...";
            btnAdd.SetBounds(grpFiles.Width - 152, 22, 140, 30);
            btnAdd.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnAdd.Click += delegate { AddSourceFiles(); };
            grpFiles.Controls.Add(btnAdd);

            btnRemove = new Button();
            btnRemove.Text = "移除选中";
            btnRemove.SetBounds(grpFiles.Width - 152, 58, 140, 30);
            btnRemove.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnRemove.Click += delegate
            {
                while (lstSources.SelectedIndices.Count > 0)
                {
                    lstSources.Items.RemoveAt(lstSources.SelectedIndices[0]);
                }
                UpdateDefaultOutput(false);
            };
            grpFiles.Controls.Add(btnRemove);

            btnEdit = new Button();
            btnEdit.Text = "编辑选中源文件";
            btnEdit.SetBounds(grpFiles.Width - 152, 94, 140, 30);
            btnEdit.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnEdit.Click += delegate { EditSelectedSource(); };
            grpFiles.Controls.Add(btnEdit);

            // ---- 输出文件 ----
            Label lblOut = new Label();
            lblOut.Text = "输出 HEX:";
            lblOut.SetBounds(12, 172, 70, 22);
            Controls.Add(lblOut);

            txtOutput = new TextBox();
            txtOutput.SetBounds(90, 168, W - 184, 24);
            txtOutput.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            Controls.Add(txtOutput);

            btnOutput = new Button();
            btnOutput.Text = "选择...";
            btnOutput.SetBounds(W - 86, 166, 70, 28);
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

            // ---- 2. 编译选项 ----
            grpOptions = new GroupBox();
            grpOptions.Text = "2. 目标芯片与编译选项（arm-none-eabi-gcc）";
            grpOptions.SetBounds(12, 204, W - 24, 292);
            grpOptions.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            Controls.Add(grpOptions);

            int ow = grpOptions.Width;

            // Row A
            Label lDev = new Label(); lDev.Text = "器件预设:"; lDev.SetBounds(12, 28, 66, 22);
            grpOptions.Controls.Add(lDev);
            cmbDevice = new ComboBox();
            cmbDevice.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbDevice.SetBounds(80, 24, 356, 24);
            foreach (DevicePreset p in DeviceDb.Presets) cmbDevice.Items.Add(p.Name);
            cmbDevice.SelectedIndex = 0;
            for (int i = 0; i < DeviceDb.Presets.Count; i++)
            {
                if (DeviceDb.Presets[i].Id == "stm32f103c8") { cmbDevice.SelectedIndex = i; break; }
            }
            cmbDevice.SelectedIndexChanged += delegate { if (!updatingDevice) ApplyDevicePreset(cmbDevice.SelectedIndex); };
            grpOptions.Controls.Add(cmbDevice);

            Label lCpu = new Label(); lCpu.Text = "内核:"; lCpu.SetBounds(446, 28, 40, 22);
            grpOptions.Controls.Add(lCpu);
            cmbCpu = new ComboBox();
            cmbCpu.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbCpu.Items.AddRange(new object[] { "cortex-m0", "cortex-m0plus", "cortex-m3", "cortex-m4", "cortex-m7", "cortex-m33" });
            cmbCpu.SetBounds(488, 24, 130, 24);
            cmbCpu.SelectedIndexChanged += delegate { UpdateFpuItems(); };
            grpOptions.Controls.Add(cmbCpu);

            Label lFpu = new Label(); lFpu.Text = "FPU:"; lFpu.SetBounds(628, 28, 40, 22);
            grpOptions.Controls.Add(lFpu);
            cmbFpu = new ComboBox();
            cmbFpu.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbFpu.SetBounds(670, 24, 136, 24);
            grpOptions.Controls.Add(cmbFpu);

            Label lAbi = new Label(); lAbi.Text = "浮点 ABI:"; lAbi.SetBounds(814, 28, 64, 22);
            grpOptions.Controls.Add(lAbi);
            cmbFloatAbi = new ComboBox();
            cmbFloatAbi.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbFloatAbi.Items.AddRange(new object[] { "soft", "softfp", "hard" });
            cmbFloatAbi.SetBounds(880, 24, 92, 24);
            cmbFloatAbi.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            grpOptions.Controls.Add(cmbFloatAbi);

            // Row B
            Label lOpt = new Label(); lOpt.Text = "优化:"; lOpt.SetBounds(12, 62, 44, 22);
            grpOptions.Controls.Add(lOpt);
            cmbOpt = new ComboBox();
            cmbOpt.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbOpt.Items.AddRange(new object[] { "Os（体积优先）", "O2（速度优先）", "O0（不优化）", "Og（调试）", "O3（激进优化）" });
            cmbOpt.SelectedIndex = 0;
            cmbOpt.SetBounds(58, 58, 140, 24);
            grpOptions.Controls.Add(cmbOpt);

            Label lStd = new Label(); lStd.Text = "C 标准:"; lStd.SetBounds(214, 62, 56, 22);
            grpOptions.Controls.Add(lStd);
            cmbStd = new ComboBox();
            cmbStd.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbStd.Items.AddRange(new object[] { "c11", "c99", "c89", "c17", "gnu11", "gnu99" });
            cmbStd.SelectedIndex = 0;
            cmbStd.SetBounds(274, 58, 84, 24);
            grpOptions.Controls.Add(cmbStd);

            Label lDef = new Label(); lDef.Text = "宏定义 (--define):"; lDef.SetBounds(376, 62, 118, 22);
            grpOptions.Controls.Add(lDef);
            txtDefine = new TextBox();
            txtDefine.SetBounds(496, 58, 198, 24);
            grpOptions.Controls.Add(txtDefine);

            Label lHdr = new Label(); lHdr.Text = "中断向量头文件:"; lHdr.SetBounds(706, 62, 100, 22);
            grpOptions.Controls.Add(lHdr);
            txtHeader = new TextBox();
            txtHeader.SetBounds(810, 58, 174, 24);
            txtHeader.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            grpOptions.Controls.Add(txtHeader);

            // Row C
            AddLabeledText(grpOptions, "Flash 起始:", 12, 92, 72, 104, out txtFlashOrigin, "0x08000000");
            AddLabeledText(grpOptions, "Flash 大小:", 200, 92, 72, 104, out txtFlashSize, "0x10000");
            AddLabeledText(grpOptions, "RAM 起始:", 388, 92, 72, 104, out txtRamOrigin, "0x20000000");
            AddLabeledText(grpOptions, "RAM 大小:", 576, 92, 72, 104, out txtRamSize, "0x5000");
            AddLabeledText(grpOptions, "栈保留:", 764, 92, 56, 84, out txtStackSize, "0x400");

            // Row D
            AddLabeledText(grpOptions, "堆保留:", 12, 122, 72, 104, out txtHeapSize, "0x200");
            Label lInc = new Label(); lInc.Text = "附加头文件目录 (-I，分号分隔):"; lInc.SetBounds(206, 126, 210, 22);
            grpOptions.Controls.Add(lInc);
            txtInclude = new TextBox();
            txtInclude.SetBounds(420, 122, ow - 432, 24);
            txtInclude.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            grpOptions.Controls.Add(txtInclude);

            // Row E
            Label lExtra = new Label(); lExtra.Text = "附加 GCC 参数:"; lExtra.SetBounds(12, 156, 104, 22);
            grpOptions.Controls.Add(lExtra);
            txtExtra = new TextBox();
            txtExtra.SetBounds(120, 152, 400, 24);
            grpOptions.Controls.Add(txtExtra);

            chkBin = new CheckBox(); chkBin.Text = "同时生成 .bin"; chkBin.SetBounds(534, 152, 120, 24);
            grpOptions.Controls.Add(chkBin);
            chkLst = new CheckBox(); chkLst.Text = "生成反汇编 .lst"; chkLst.SetBounds(660, 152, 132, 24);
            grpOptions.Controls.Add(chkLst);
            chkMap = new CheckBox(); chkMap.Text = "生成 .map"; chkMap.Checked = true; chkMap.SetBounds(800, 152, 110, 24);
            grpOptions.Controls.Add(chkMap);

            // Row F
            chkAutoStartup = new CheckBox();
            chkAutoStartup.Text = "自动生成启动文件（向量表 + Reset_Handler）";
            chkAutoStartup.Checked = true;
            chkAutoStartup.SetBounds(12, 182, 300, 24);
            grpOptions.Controls.Add(chkAutoStartup);

            chkAutoLd = new CheckBox();
            chkAutoLd.Text = "自动生成链接脚本（按上方 Flash / RAM 布局）";
            chkAutoLd.Checked = true;
            chkAutoLd.SetBounds(330, 182, 330, 24);
            grpOptions.Controls.Add(chkAutoLd);

            Label hint = new Label();
            hint.Text = "提示：不勾选“自动生成启动文件”时，需要你在源码里自己提供 Reset_Handler 和中断向量表（如 ST 的 startup_stm32*.s）。";
            hint.ForeColor = Color.DimGray;
            hint.SetBounds(12, 208, ow - 30, 20);
            hint.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            grpOptions.Controls.Add(hint);

            // Row G 工具链
            Label lTool = new Label(); lTool.Text = "工具链 (arm-none-eabi-gcc):"; lTool.SetBounds(12, 238, 160, 22);
            grpOptions.Controls.Add(lTool);
            txtTool = new TextBox();
            txtTool.SetBounds(176, 234, ow - 290, 24);
            txtTool.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            grpOptions.Controls.Add(txtTool);
            btnToolBrowse = new Button();
            btnToolBrowse.Text = "浏览...";
            btnToolBrowse.SetBounds(ow - 182, 232, 78, 28);
            btnToolBrowse.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnToolBrowse.Click += delegate { BrowseToolchain(); };
            grpOptions.Controls.Add(btnToolBrowse);
            btnOpenToolDir = new Button();
            btnOpenToolDir.Text = "打开目录";
            btnOpenToolDir.SetBounds(ow - 98, 232, 84, 28);
            btnOpenToolDir.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnOpenToolDir.Click += delegate { OpenToolchainDir(); };
            grpOptions.Controls.Add(btnOpenToolDir);

            lblToolVersion = new Label();
            lblToolVersion.Text = "工具链：正在检测...";
            lblToolVersion.ForeColor = Color.DimGray;
            lblToolVersion.SetBounds(12, 264, ow - 30, 20);
            lblToolVersion.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            lblToolVersion.AutoEllipsis = true;
            grpOptions.Controls.Add(lblToolVersion);

            // ---- 按钮区 ----
            btnBuild = new Button();
            btnBuild.Text = "开始编译 → 生成 HEX";
            btnBuild.Font = new Font("Microsoft YaHei UI", 10F, FontStyle.Bold);
            btnBuild.SetBounds(W - 384, 506, 190, 40);
            btnBuild.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnBuild.Click += delegate { StartBuild(); };
            Controls.Add(btnBuild);

            btnOpenOut = new Button();
            btnOpenOut.Text = "打开输出目录";
            btnOpenOut.SetBounds(W - 184, 506, 168, 40);
            btnOpenOut.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnOpenOut.Click += delegate
            {
                string p = txtOutput.Text.Trim();
                if (p.Length == 0) return;
                try
                {
                    string dir = Path.GetDirectoryName(Path.GetFullPath(p));
                    if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
                        System.Diagnostics.Process.Start("explorer.exe", "\"" + dir + "\"");
                }
                catch (Exception ex) { MessageBox.Show(this, ex.Message); }
            };
            Controls.Add(btnOpenOut);

            lblStatus = new Label();
            lblStatus.Text = "就绪";
            lblStatus.SetBounds(14, 516, W - 420, 22);
            lblStatus.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            lblStatus.AutoEllipsis = true;
            Controls.Add(lblStatus);

            // ---- 3. 日志 ----
            grpLog = new GroupBox();
            grpLog.Text = "3. 编译日志";
            grpLog.SetBounds(12, 554, W - 24, H - 566);
            grpLog.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            Controls.Add(grpLog);

            txtLog = new TextBox();
            txtLog.Multiline = true;
            txtLog.ReadOnly = true;
            txtLog.ScrollBars = ScrollBars.Both;
            txtLog.WordWrap = false;
            txtLog.Font = new Font("Consolas", 9F);
            txtLog.SetBounds(10, 22, grpLog.Width - 150, grpLog.Height - 36);
            txtLog.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            grpLog.Controls.Add(txtLog);

            btnClearLog = new Button();
            btnClearLog.Text = "清空日志";
            btnClearLog.SetBounds(grpLog.Width - 132, 22, 118, 30);
            btnClearLog.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnClearLog.Click += delegate { txtLog.Clear(); };
            grpLog.Controls.Add(btnClearLog);

            btnOpenLog = new Button();
            btnOpenLog.Text = "保存日志...";
            btnOpenLog.SetBounds(grpLog.Width - 132, 60, 118, 30);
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

        /// <summary>根据源文件里的 #include "stm32xxxx.h" 自动选择匹配的器件预设。</summary>
        private void AutoSelectDevice(string sourcePath)
        {
            try
            {
                if (!File.Exists(sourcePath)) return;
                string text = File.ReadAllText(sourcePath, Encoding.GetEncoding(936));
                System.Text.RegularExpressions.Match m = System.Text.RegularExpressions.Regex.Match(
                    text, @"#\s*include\s*[<""](stm32[a-z0-9]+\.h)[>""]", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                if (!m.Success) return;
                string header = m.Groups[1].Value.ToLowerInvariant();
                for (int i = 0; i < DeviceDb.Presets.Count; i++)
                {
                    DevicePreset p = DeviceDb.Presets[i];
                    if (!string.IsNullOrEmpty(p.Header) && p.Header.ToLowerInvariant() == header)
                    {
                        if (cmbDevice.SelectedIndex != i)
                        {
                            cmbDevice.SelectedIndex = i;
                            ApplyDevicePreset(i);
                        }
                        return;
                    }
                }
            }
            catch { }
        }

        private void ApplyDevicePreset(int index)
        {
            if (index < 0 || index >= DeviceDb.Presets.Count) return;
            DevicePreset p = DeviceDb.Presets[index];
            updatingDevice = true;
            try
            {
                cmbCpu.SelectedItem = p.Cpu;
                if (cmbCpu.SelectedIndex < 0) cmbCpu.SelectedIndex = 2;
                UpdateFpuItems();
                cmbFpu.SelectedItem = "none";
                if (cmbFpu.SelectedIndex < 0) cmbFpu.SelectedIndex = 0;
                cmbFloatAbi.SelectedIndex = 0;
                txtFlashOrigin.Text = "0x" + p.FlashOrigin.ToString("X");
                txtFlashSize.Text = "0x" + p.FlashSize.ToString("X");
                txtRamOrigin.Text = "0x" + p.RamOrigin.ToString("X");
                txtRamSize.Text = "0x" + p.RamSize.ToString("X");
                txtDefine.Text = p.Define;
                txtHeader.Text = p.Header;
            }
            finally { updatingDevice = false; }
        }

        private void UpdateFpuItems()
        {
            string cpu = cmbCpu.SelectedItem == null ? "cortex-m3" : cmbCpu.SelectedItem.ToString();
            string[] fpus;
            if (cpu == "cortex-m4") fpus = new string[] { "none", "fpv4-sp-d16" };
            else if (cpu == "cortex-m7") fpus = new string[] { "none", "fpv5-sp-d16", "fpv5-d16" };
            else fpus = new string[] { "none" };
            string cur = cmbFpu.SelectedItem == null ? "none" : cmbFpu.SelectedItem.ToString();
            cmbFpu.Items.Clear();
            cmbFpu.Items.AddRange(fpus);
            if (Array.IndexOf(fpus, cur) >= 0) cmbFpu.SelectedItem = cur;
            else cmbFpu.SelectedIndex = 0;
            if (fpus.Length <= 1)
            {
                cmbFloatAbi.SelectedItem = "soft";
            }
        }

        private void DetectToolchainAsync()
        {
            Task<string>.Factory.StartNew(delegate
            {
                return Builder.DetectToolchainVersion(txtTool.Text.Trim());
            }).ContinueWith(delegate(Task<string> t)
            {
                if (IsDisposed) return;
                try
                {
                    BeginInvoke((Action)delegate
                    {
                        if (t.IsFaulted || string.IsNullOrEmpty(t.Result))
                        {
                            lblToolVersion.Text = "工具链：未检测到 arm-none-eabi-gcc（请检查 tools\\arm-gcc\\bin 或手动指定）";
                            lblToolVersion.ForeColor = Color.Firebrick;
                        }
                        else
                        {
                            lblToolVersion.Text = "工具链：" + t.Result;
                            lblToolVersion.ForeColor = Color.DarkGreen;
                        }
                    });
                }
                catch { }
            });
        }

        private void BrowseToolchain()
        {
            OpenFileDialog dlg = new OpenFileDialog();
            dlg.Title = "选择 arm-none-eabi-gcc.exe（或工具链 bin 目录）";
            dlg.Filter = "arm-none-eabi-gcc.exe|arm-none-eabi-gcc.exe|所有文件 (*.*)|*.*";
            if (dlg.ShowDialog(this) == DialogResult.OK)
            {
                txtTool.Text = dlg.FileName;
                DetectToolchainAsync();
            }
        }

        private void OpenToolchainDir()
        {
            try
            {
                string baseDir = Builder.FindBaseDir();
                string dir = Path.Combine(Path.Combine(Path.Combine(baseDir, "tools"), "arm-gcc"), "bin");
                if (Directory.Exists(dir)) System.Diagnostics.Process.Start("explorer.exe", "\"" + dir + "\"");
                else MessageBox.Show(this, "未找到工具链目录: " + dir);
            }
            catch (Exception ex) { MessageBox.Show(this, ex.Message); }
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
                        foreach (string c in Directory.GetFiles(f, "*.s")) AddSourceToList(c);
                    }
                    else if (f.EndsWith(".c", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".s", StringComparison.OrdinalIgnoreCase))
                    {
                        AddSourceToList(f);
                        AutoSelectDevice(f);
                    }
                    else if (f.EndsWith(".h", StringComparison.OrdinalIgnoreCase))
                    {
                        txtInclude.Text = Path.GetDirectoryName(f);
                    }
                }
                UpdateDefaultOutput(false);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "拖入失败: " + ex.Message);
            }
        }

        private void AddSourceFiles()
        {
            OpenFileDialog dlg = new OpenFileDialog();
            dlg.Title = "选择 C / 汇编源文件";
            dlg.Filter = "C / 汇编源文件 (*.c;*.s)|*.c;*.s|C 源文件 (*.c)|*.c|汇编文件 (*.s)|*.s|所有文件 (*.*)|*.*";
            dlg.Multiselect = true;
            if (dlg.ShowDialog(this) != DialogResult.OK) return;
            foreach (string f in dlg.FileNames)
            {
                AddSourceToList(f);
                AutoSelectDevice(f);
            }
            UpdateDefaultOutput(false);
        }

        private void AddSourceToList(string path)
        {
            for (int i = 0; i < lstSources.Items.Count; i++)
            {
                if (string.Equals(lstSources.Items[i].ToString(), path, StringComparison.OrdinalIgnoreCase)) return;
            }
            lstSources.Items.Add(path);
        }

        private void UpdateDefaultOutput(bool force)
        {
            if (lstSources.Items.Count == 0) return;
            string cur = txtOutput.Text.Trim();
            if (!force && cur.Length > 0 && !string.Equals(cur, lastAutoOutput, StringComparison.OrdinalIgnoreCase)) return;
            string def = Path.ChangeExtension(lstSources.Items[0].ToString(), ".hex");
            txtOutput.Text = def;
            lastAutoOutput = def;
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
            int di = cmbDevice.SelectedIndex;
            opt.DeviceId = di >= 0 ? DeviceDb.Presets[di].Id : "custom";
            opt.Cpu = cmbCpu.SelectedItem == null ? "" : cmbCpu.SelectedItem.ToString();
            opt.Fpu = cmbFpu.SelectedItem == null ? "none" : cmbFpu.SelectedItem.ToString();
            opt.FloatAbi = cmbFloatAbi.SelectedItem == null ? "soft" : cmbFloatAbi.SelectedItem.ToString();
            opt.Define = txtDefine.Text.Trim();
            opt.DeviceHeader = txtHeader.Text.Trim();
            opt.FlashOrigin = txtFlashOrigin.Text.Trim();
            opt.FlashSize = txtFlashSize.Text.Trim();
            opt.RamOrigin = txtRamOrigin.Text.Trim();
            opt.RamSize = txtRamSize.Text.Trim();
            opt.StackSize = txtStackSize.Text.Trim();
            opt.HeapSize = txtHeapSize.Text.Trim();
            opt.ExtraArgs = txtExtra.Text;
            opt.GenerateBin = chkBin.Checked;
            opt.GenerateLst = chkLst.Checked;
            opt.GenerateMap = chkMap.Checked;
            opt.AutoStartup = chkAutoStartup.Checked;
            opt.AutoLinkerScript = chkAutoLd.Checked;
            opt.ToolPath = txtTool.Text.Trim();
            switch (cmbOpt.SelectedIndex)
            {
                case 1: opt.Optimize = "O2"; break;
                case 2: opt.Optimize = "O0"; break;
                case 3: opt.Optimize = "Og"; break;
                case 4: opt.Optimize = "O3"; break;
                default: opt.Optimize = "Os"; break;
            }
            opt.Standard = cmbStd.SelectedItem == null ? "c11" : cmbStd.SelectedItem.ToString();
            if (txtInclude.Text.Trim().Length > 0)
            {
                foreach (string d in txtInclude.Text.Split(';'))
                {
                    string t = d.Trim().Trim('"');
                    if (t.Length > 0) opt.IncludeDirs.Add(t);
                }
            }
            if (sources.Count == 0) { error = "请先添加 .c / .s 源文件。"; return null; }
            if (opt.OutputPath.Length == 0) { error = "请指定输出 HEX 文件。"; return null; }
            if (!opt.AutoStartup)
            {
                // 如果关闭自动启动文件，检查用户源文件里是否可能出现 Reset_Handler：
                // 这里只做提示，由链接器最终判断
            }
            if (!opt.AutoLinkerScript)
            {
                error = "不支持在界面关闭自动生成链接脚本：请改用命令行 --ld 指定自定义链接脚本。";
                return null;
            }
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
                MessageBox.Show(this, error, "arm2hex", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            btnBuild.Enabled = false;
            lblStatus.ForeColor = Color.Black;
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
                        lblStatus.ForeColor = Color.Firebrick;
                        txtLog.AppendText("内部错误: " + t.Exception.Message + Environment.NewLine);
                        return;
                    }
                    BuildResult r = t.Result;
                    if (r.Log.Length > 0) txtLog.AppendText(r.Log + Environment.NewLine);
                    if (r.Status == BuildStatus.Success)
                    {
                        lblStatus.Text = "编译成功: " + Path.GetFileName(r.HexPath) +
                            (r.MemorySummary.Length > 0 ? "  |  " + r.MemorySummary : "");
                        lblStatus.ForeColor = Color.DarkGreen;
                        txtLog.AppendText("成功 -> " + r.HexPath + Environment.NewLine);
                        txtLog.AppendText("----------------------------------------" + Environment.NewLine + Environment.NewLine);
                        txtLog.SelectionStart = txtLog.TextLength;
                        txtLog.ScrollToCaret();
                        DialogResult dr = MessageBox.Show(this,
                            "编译成功！\r\n\r\nHEX: " + r.HexPath +
                            (r.ElfPath.Length > 0 ? "\r\nELF: " + r.ElfPath : "") +
                            (r.BinPath.Length > 0 ? "\r\nBIN: " + r.BinPath : "") +
                            (r.LstPath.Length > 0 ? "\r\nLST: " + r.LstPath : "") +
                            (r.MapPath.Length > 0 ? "\r\nMAP: " + r.MapPath : "") +
                            (r.MemorySummary.Length > 0 ? "\r\n\r\n" + r.MemorySummary : "") +
                            "\r\n\r\n是否打开输出目录？",
                            "arm2hex", MessageBoxButtons.YesNo, MessageBoxIcon.Information);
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
            dlg.FileName = "arm2hex_log.txt";
            if (dlg.ShowDialog(this) != DialogResult.OK) return;
            try { File.WriteAllText(dlg.FileName, txtLog.Text, new UTF8Encoding(true)); }
            catch (Exception ex) { MessageBox.Show(this, ex.Message); }
        }
    }
}
