using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace Arm2Hex
{
    public enum BuildStatus
    {
        Success,
        CompileError,
        ToolNotFound,
        InvalidInput,
        InternalError
    }

    public class BuildOptions
    {
        public List<string> SourceFiles = new List<string>();
        public string OutputPath = "";
        public string DeviceId = "stm32f103c8";
        public string Cpu = "";
        public string Fpu = "none";
        public string FloatAbi = "soft";
        public string Define = "";
        public string DeviceHeader = "";
        public string FlashOrigin = "";
        public string FlashSize = "";
        public string RamOrigin = "";
        public string RamSize = "";
        public string StackSize = "";
        public string HeapSize = "";
        public string Optimize = "Os";
        public string Standard = "c11";
        public bool GenerateBin = false;
        public bool GenerateLst = false;
        public bool GenerateMap = true;
        public bool AutoStartup = true;
        public bool AutoLinkerScript = true;
        public string StartupFile = "";
        public string LinkerScript = "";
        public bool UseNanoSpecs = true;
        public bool NoStartupFiles = true;
        public int IrqCount = 0;
        public string ExtraArgs = "";
        public List<string> IncludeDirs = new List<string>();
        public string ToolPath = "";
        public bool KeepBuildDir = true;
    }

    public class BuildResult
    {
        public BuildStatus Status = BuildStatus.InternalError;
        public string Message = "";
        public string Log = "";
        public string HexPath = "";
        public string BinPath = "";
        public string ElfPath = "";
        public string LstPath = "";
        public string MapPath = "";
        public string BuildDir = "";
        public string MemorySummary = "";
        public long FlashUsed = -1;
        public long RamUsed = -1;
        public long FlashSize = -1;
        public long RamSize = -1;
        public long CodeSize = -1;
        public long DataSize = -1;
        public long BssSize = -1;
    }

    public class Builder
    {
        private string gccExe;
        private string objcopyExe;
        private string objdumpExe;
        private string sizeExe;
        private string toolBinDir;
        private string cmsisIncDir;
        private string baseDir;
        private string buildDir;
        private StringBuilder log = new StringBuilder();

        public static string ExeDir()
        {
            string loc = System.Reflection.Assembly.GetExecutingAssembly().Location;
            return Path.GetDirectoryName(loc);
        }

        public static string FindBaseDir()
        {
            string d = ExeDir();
            string cur = d;
            for (int i = 0; i < 5 && !string.IsNullOrEmpty(cur); i++)
            {
                if (File.Exists(Path.Combine(cur, "tools", "arm-gcc", "bin", "arm-none-eabi-gcc.exe"))) return cur;
                DirectoryInfo di = new DirectoryInfo(cur);
                if (di.Parent == null) break;
                cur = di.Parent.FullName;
            }
            return d;
        }

        private static bool IsToolBin(string dir)
        {
            return File.Exists(Path.Combine(dir, "arm-none-eabi-gcc.exe")) &&
                   File.Exists(Path.Combine(dir, "arm-none-eabi-objcopy.exe"));
        }

        private bool LocateToolchain(BuildOptions opt, out string error)
        {
            error = null;
            baseDir = FindBaseDir();

            List<string> candidates = new List<string>();
            if (!string.IsNullOrEmpty(opt.ToolPath) && opt.ToolPath.Trim().Length > 0)
            {
                string p = opt.ToolPath.Trim().Trim('"');
                if (Directory.Exists(p))
                {
                    candidates.Add(Path.Combine(p, "arm-none-eabi-gcc.exe"));
                    candidates.Add(Path.Combine(p, "bin", "arm-none-eabi-gcc.exe"));
                }
                else candidates.Add(p);
            }
            string env = Environment.GetEnvironmentVariable("ARM2HEX_GCC");
            if (!string.IsNullOrEmpty(env) && env.Trim().Length > 0)
            {
                string p = env.Trim().Trim('"');
                if (Directory.Exists(p))
                {
                    candidates.Add(Path.Combine(p, "arm-none-eabi-gcc.exe"));
                    candidates.Add(Path.Combine(p, "bin", "arm-none-eabi-gcc.exe"));
                }
                else candidates.Add(p);
            }
            // 内置工具链：程序所在目录向上查找 tools\arm-gcc\bin
            candidates.Add(Path.Combine(baseDir, "tools", "arm-gcc", "bin", "arm-none-eabi-gcc.exe"));
            string envPath = Environment.GetEnvironmentVariable("PATH");
            if (!string.IsNullOrEmpty(envPath))
            {
                foreach (string piece in envPath.Split(';'))
                {
                    string d = piece.Trim().Trim('"');
                    if (d.Length == 0) continue;
                    try { candidates.Add(Path.Combine(d, "arm-none-eabi-gcc.exe")); } catch { }
                }
            }

            foreach (string gcc in candidates)
            {
                string dir;
                try { dir = Path.GetDirectoryName(Path.GetFullPath(gcc)); } catch { continue; }
                if (dir == null || !IsToolBin(dir)) continue;
                string objcopy = Path.Combine(dir, "arm-none-eabi-objcopy.exe");
                string objdump = Path.Combine(dir, "arm-none-eabi-objdump.exe");
                string size = Path.Combine(dir, "arm-none-eabi-size.exe");
                if (!File.Exists(objcopy) || !File.Exists(objdump) || !File.Exists(size)) continue;
                gccExe = Path.Combine(dir, "arm-none-eabi-gcc.exe");
                objcopyExe = objcopy;
                objdumpExe = objdump;
                sizeExe = size;
                toolBinDir = dir;
                return true;
            }

            error = "未找到 arm-none-eabi-gcc 工具链。请确认 " +
                    Path.Combine(Path.Combine(Path.Combine(baseDir, "tools"), "arm-gcc"), "bin") +
                    " 下存在 arm-none-eabi-gcc.exe，或把 ARM GCC 的 bin 目录加入 PATH，" +
                    "或设置环境变量 ARM2HEX_GCC 指向该目录（也可在界面/命令行指定）。";
            return false;
        }

        public static string FindCmsisIncludeDir()
        {
            string b = FindBaseDir();
            string p = Path.Combine(Path.Combine(Path.Combine(b, "tools"), "cmsis"), "include");
            return Directory.Exists(p) ? p : null;
        }

        public static string DetectToolchainVersion(string toolPath)
        {
            try
            {
                Builder b = new Builder();
                BuildOptions o = new BuildOptions();
                o.ToolPath = toolPath;
                string err;
                if (!b.LocateToolchain(o, out err)) return null;
                int code;
                string output;
                if (!b.RunTool(b.gccExe, new List<string> { "--version" }, b.toolBinDir, out code, out output)) return null;
                if (code != 0) return null;
                string first = output.Replace("\r\n", "\n").Split('\n')[0].Trim();
                return first;
            }
            catch { return null; }
        }

        public BuildResult Build(BuildOptions opt)
        {
            BuildResult result = new BuildResult();
            log = new StringBuilder();

            try
            {
                string error;
                if (!ValidateAndNormalize(opt, out error))
                {
                    result.Status = BuildStatus.InvalidInput;
                    result.Message = error;
                    result.Log = error;
                    return result;
                }

                if (!LocateToolchain(opt, out error))
                {
                    result.Status = BuildStatus.ToolNotFound;
                    result.Message = error;
                    result.Log = error;
                    return result;
                }
                cmsisIncDir = FindCmsisIncludeDir();

                string outDir = Path.GetDirectoryName(opt.OutputPath);
                if (string.IsNullOrEmpty(outDir)) outDir = Directory.GetCurrentDirectory();
                Directory.CreateDirectory(outDir);

                buildDir = Path.Combine(outDir, ".arm2hex_build");
                result.BuildDir = buildDir;
                if (Directory.Exists(buildDir))
                {
                    try { Directory.Delete(buildDir, true); } catch { }
                }
                Directory.CreateDirectory(buildDir);

                log.AppendLine("工具链: " + gccExe);
                log.AppendLine("目标: " + opt.Cpu + "  FPU=" + (string.IsNullOrEmpty(opt.Fpu) ? "none" : opt.Fpu) +
                               "  ABI=" + opt.FloatAbi + "  优化=" + opt.Optimize);

                // ---- 启动文件 ----
                string startupObj = null;
                if (opt.AutoStartup)
                {
                    SortedDictionary<int, string> irqs = new SortedDictionary<int, string>();
                    string headerPath = FindDeviceHeader(opt);
                    if (headerPath != null)
                    {
                        irqs = DeviceDb.ParseIrqs(headerPath);
                        log.AppendLine("器件头文件: " + headerPath + "（发现 " + irqs.Count + " 个外设中断编号）");
                    }
                    else if (!string.IsNullOrEmpty(opt.DeviceHeader))
                    {
                        log.AppendLine("[警告] 未找到器件头文件 " + opt.DeviceHeader + "，中断向量表只放内核异常（可用 --irq-count 手动指定数量）");
                    }
                    int maxIrq = opt.IrqCount - 1;
                    foreach (KeyValuePair<int, string> kv in irqs) if (kv.Key > maxIrq) maxIrq = kv.Key;
                    if (opt.IrqCount > 0 && maxIrq > opt.IrqCount - 1) maxIrq = opt.IrqCount - 1;

                    string startupPath = Path.Combine(buildDir, "startup.c");
                    File.WriteAllText(startupPath, DeviceDb.GenerateStartup(opt.Cpu, irqs, maxIrq + 1), new UTF8Encoding(false));
                    startupObj = Path.Combine(buildDir, "startup.o");
                    log.AppendLine("== 生成并编译启动文件 ==");
                    List<string> sargs = new List<string>();
                    AddCpuArgs(sargs, opt);
                    sargs.Add("-" + opt.Optimize);
                    sargs.Add("-c");
                    sargs.Add(startupPath);
                    sargs.Add("-o");
                    sargs.Add(startupObj);
                    int sc;
                    string sout;
                    if (!RunTool(gccExe, sargs, buildDir, out sc, out sout))
                    {
                        result.Status = BuildStatus.InternalError;
                        result.Message = "启动 arm-none-eabi-gcc 失败";
                        result.Log = log.ToString();
                        return result;
                    }
                    AppendOutput(sout, startupPath, startupPath);
                    if (sc != 0 || !File.Exists(startupObj))
                    {
                        result.Status = BuildStatus.CompileError;
                        result.Message = "启动文件编译失败（退出码 " + sc + "）";
                        result.Log = log.ToString();
                        return result;
                    }
                }
                else if (!string.IsNullOrEmpty(opt.StartupFile))
                {
                    // 用户手动提供的启动文件当作普通源文件一起编译
                }

                // ---- 链接脚本 ----
                string linkerPath;
                if (opt.AutoLinkerScript)
                {
                    linkerPath = Path.Combine(buildDir, "linker.ld");
                    long stack = string.IsNullOrEmpty(opt.StackSize) ? 0x400 : ParseNum(opt.StackSize);
                    long heap = string.IsNullOrEmpty(opt.HeapSize) ? 0x200 : ParseNum(opt.HeapSize);
                    File.WriteAllText(linkerPath,
                        DeviceDb.GenerateLinkerScript(ParseNum(opt.FlashOrigin), ParseNum(opt.FlashSize),
                            ParseNum(opt.RamOrigin), ParseNum(opt.RamSize), stack, heap),
                        new UTF8Encoding(false));
                }
                else
                {
                    linkerPath = Path.GetFullPath(opt.LinkerScript.Trim());
                    if (!File.Exists(linkerPath))
                    {
                        result.Status = BuildStatus.InvalidInput;
                        result.Message = "指定的链接脚本不存在: " + linkerPath;
                        result.Log = log.ToString();
                        return result;
                    }
                }

                // ---- 编译源文件 ----
                List<string> sources = new List<string>(opt.SourceFiles);
                if (!opt.AutoStartup && !string.IsNullOrEmpty(opt.StartupFile))
                {
                    string sp = Path.GetFullPath(opt.StartupFile.Trim());
                    if (!sources.Contains(sp)) sources.Add(sp);
                }

                List<string> sourceDirs = new List<string>();
                foreach (string f in sources)
                {
                    string d = Path.GetDirectoryName(f);
                    if (!string.IsNullOrEmpty(d) && !sourceDirs.Contains(d)) sourceDirs.Add(d);
                }

                List<string> objFiles = new List<string>();
                if (startupObj != null) objFiles.Add(startupObj);

                for (int i = 0; i < sources.Count; i++)
                {
                    string src = sources[i];
                    string ext = Path.GetExtension(src).ToLowerInvariant();
                    string obj = Path.Combine(buildDir, "src_" + i.ToString() + ".o");

                    List<string> args = new List<string>();
                    args.Add("-c");
                    AddCompileArgs(args, opt, sourceDirs);
                    if (ext == ".s")
                    {
                        args.Add("-x");
                        args.Add("assembler-with-cpp");
                    }
                    args.Add("-o");
                    args.Add(obj);
                    args.Add(src);

                    log.AppendLine("== 编译 " + Path.GetFileName(src) + " ==");
                    log.AppendLine("> " + gccExe + " " + JoinArgs(args));
                    int code;
                    string output;
                    if (!RunTool(gccExe, args, buildDir, out code, out output))
                    {
                        result.Status = BuildStatus.InternalError;
                        result.Message = "启动 arm-none-eabi-gcc 失败";
                        result.Log = log.ToString();
                        return result;
                    }
                    AppendOutput(output, src, null);
                    if (code != 0 || !File.Exists(obj))
                    {
                        result.Status = BuildStatus.CompileError;
                        result.Message = "编译失败: " + Path.GetFileName(src) + "（退出码 " + code + "）";
                        result.Log = log.ToString();
                        return result;
                    }
                    objFiles.Add(obj);
                }

                // ---- 链接 ----
                string elfPath = Path.Combine(buildDir, "firmware.elf");
                string mapPath = opt.GenerateMap ? Path.Combine(buildDir, "firmware.map") : null;
                List<string> linkArgs = new List<string>();
                AddCpuArgs(linkArgs, opt);
                if (opt.NoStartupFiles) linkArgs.Add("-nostartfiles");
                if (opt.UseNanoSpecs)
                {
                    linkArgs.Add("--specs=nano.specs");
                    linkArgs.Add("--specs=nosys.specs");
                }
                linkArgs.Add("-T");
                linkArgs.Add(linkerPath);
                linkArgs.Add("-Wl,--gc-sections");
                linkArgs.Add("-Wl,--print-memory-usage");
                if (mapPath != null)
                {
                    linkArgs.Add("-Wl,-Map=" + mapPath);
                }
                linkArgs.Add("-o");
                linkArgs.Add(elfPath);
                linkArgs.AddRange(objFiles);
                linkArgs.Add("-lm");
                linkArgs.AddRange(SplitArgs(opt.ExtraArgs));

                log.AppendLine("== 链接 ==");
                log.AppendLine("> " + gccExe + " " + JoinArgs(linkArgs));
                int lc;
                string lout;
                if (!RunTool(gccExe, linkArgs, buildDir, out lc, out lout))
                {
                    result.Status = BuildStatus.InternalError;
                    result.Message = "启动 arm-none-eabi-gcc 失败";
                    result.Log = log.ToString();
                    return result;
                }
                AppendOutput(lout, null, null);
                ParseMemoryUsage(lout, result);
                if (lc != 0 || !File.Exists(elfPath))
                {
                    result.Status = BuildStatus.CompileError;
                    result.Message = "链接失败（退出码 " + lc + "）。常见原因：未实现 Reset_Handler / 未定义函数、Flash 或 RAM 容量设置不足、未启用自动启动文件。";
                    result.Log = log.ToString();
                    return result;
                }
                result.ElfPath = Path.ChangeExtension(opt.OutputPath, ".elf");
                try { File.Copy(elfPath, result.ElfPath, true); } catch { result.ElfPath = elfPath; }
                if (mapPath != null && File.Exists(mapPath))
                {
                    result.MapPath = Path.ChangeExtension(opt.OutputPath, ".map");
                    try { File.Copy(mapPath, result.MapPath, true); } catch { result.MapPath = mapPath; }
                }

                // ---- 转 HEX ----
                log.AppendLine("== 生成 Intel HEX ==");
                List<string> ocArgs = new List<string>();
                ocArgs.Add("-O");
                ocArgs.Add("ihex");
                ocArgs.Add(elfPath);
                ocArgs.Add(opt.OutputPath);
                int oc;
                string oout;
                if (!RunTool(objcopyExe, ocArgs, buildDir, out oc, out oout))
                {
                    result.Status = BuildStatus.InternalError;
                    result.Message = "启动 arm-none-eabi-objcopy 失败";
                    result.Log = log.ToString();
                    return result;
                }
                if (oout.Trim().Length > 0) AppendOutput(oout, null, null);
                if (oc != 0 || !File.Exists(opt.OutputPath))
                {
                    result.Status = BuildStatus.CompileError;
                    result.Message = "生成 HEX 失败（退出码 " + oc + "）";
                    result.Log = log.ToString();
                    return result;
                }
                result.HexPath = opt.OutputPath;

                // 验证 HEX
                string hexText;
                try { hexText = File.ReadAllText(opt.OutputPath, Encoding.ASCII); }
                catch (Exception ex)
                {
                    result.Status = BuildStatus.InternalError;
                    result.Message = "写出 HEX 失败: " + ex.Message;
                    result.Log = log.ToString();
                    return result;
                }
                IntelHexInfo info = IntelHex.Parse(hexText);
                if (!info.Ok)
                {
                    result.Status = BuildStatus.InternalError;
                    result.Message = "生成的 HEX 校验失败: " + string.Join("; ", info.Errors.ToArray());
                    result.Log = log.ToString();
                    return result;
                }
                log.AppendLine("HEX: " + info.Summary());

                // ---- 可选 BIN ----
                if (opt.GenerateBin)
                {
                    string binPath = Path.ChangeExtension(opt.OutputPath, ".bin");
                    List<string> ba = new List<string>();
                    ba.Add("-O");
                    ba.Add("binary");
                    ba.Add(elfPath);
                    ba.Add(binPath);
                    int bc;
                    string bout;
                    if (RunTool(objcopyExe, ba, buildDir, out bc, out bout) && bc == 0 && File.Exists(binPath))
                    {
                        result.BinPath = binPath;
                        log.AppendLine("BIN: " + Path.GetFileName(binPath) + " (" + new FileInfo(binPath).Length + " 字节)");
                    }
                    else log.AppendLine("[警告] 生成 BIN 失败");
                }

                // ---- 可选 LST（反汇编 + 节头）----
                if (opt.GenerateLst)
                {
                    string lstPath = Path.ChangeExtension(opt.OutputPath, ".lst");
                    List<string> la = new List<string>();
                    la.Add("-h");
                    la.Add("-S");
                    la.Add(elfPath);
                    int lc2;
                    string lout2;
                    if (RunTool(objdumpExe, la, buildDir, out lc2, out lout2) && lc2 == 0)
                    {
                        try
                        {
                            File.WriteAllText(lstPath, lout2, new UTF8Encoding(false));
                            result.LstPath = lstPath;
                            log.AppendLine("LST: " + Path.GetFileName(lstPath));
                        }
                        catch { log.AppendLine("[警告] 写出 LST 失败"); }
                    }
                    else log.AppendLine("[警告] 生成 LST 失败");
                }

                // ---- 尺寸统计 ----
                int zc;
                string zout;
                if (RunTool(sizeExe, new List<string> { "-d", elfPath }, buildDir, out zc, out zout) && zc == 0)
                {
                    ParseSize(zout, result);
                }
                if (result.MemorySummary.Length > 0)
                {
                    log.AppendLine("内存占用: " + result.MemorySummary);
                }
                if (result.CodeSize >= 0)
                {
                    log.AppendLine("代码/数据/BSS: text=" + result.CodeSize + " data=" + result.DataSize +
                                   " bss=" + result.BssSize + " 字节");
                }

                result.Status = BuildStatus.Success;
                result.Message = "编译成功";
                result.Log = log.ToString();
                return result;
            }
            catch (Exception ex)
            {
                result.Status = BuildStatus.InternalError;
                result.Message = "内部错误: " + ex.Message;
                result.Log = log.ToString() + ex.ToString();
                return result;
            }
        }

        private bool ValidateAndNormalize(BuildOptions opt, out string error)
        {
            error = null;
            if (opt.SourceFiles == null || opt.SourceFiles.Count == 0)
            {
                error = "请至少添加一个 .c / .s 源文件。";
                return false;
            }
            List<string> cleaned = new List<string>();
            foreach (string f in opt.SourceFiles)
            {
                if (string.IsNullOrEmpty(f) || f.Trim().Length == 0) continue;
                string full = Path.GetFullPath(f.Trim());
                if (!File.Exists(full))
                {
                    error = "源文件不存在: " + full;
                    return false;
                }
                if (!cleaned.Contains(full)) cleaned.Add(full);
            }
            if (cleaned.Count == 0)
            {
                error = "请至少添加一个 .c / .s 源文件。";
                return false;
            }
            opt.SourceFiles = cleaned;

            if (string.IsNullOrEmpty(opt.OutputPath) || opt.OutputPath.Trim().Length == 0)
            {
                error = "请指定输出 .hex 文件路径。";
                return false;
            }
            string outFull = Path.GetFullPath(opt.OutputPath.Trim());
            if (outFull.EndsWith("\\") || Directory.Exists(outFull))
            {
                error = "输出路径必须是 .hex 文件，而不是目录。";
                return false;
            }
            string outDir = Path.GetDirectoryName(outFull);
            if (string.IsNullOrEmpty(outDir))
            {
                error = "输出路径无效。";
                return false;
            }
            foreach (string src in cleaned)
            {
                if (string.Equals(src, outFull, StringComparison.OrdinalIgnoreCase))
                {
                    error = "输出文件不能与源文件相同。";
                    return false;
                }
            }
            opt.OutputPath = outFull;

            // 器件预设
            DevicePreset preset = DeviceDb.Find(opt.DeviceId);
            if (preset == null) preset = DeviceDb.Get(opt.DeviceId);
            if (preset == null)
            {
                error = "未知器件: " + opt.DeviceId;
                return false;
            }

            if (string.IsNullOrEmpty(opt.Cpu) || opt.Cpu.Trim().Length == 0) opt.Cpu = preset.Cpu;
            opt.Cpu = DeviceDb.NormalizeCpu(opt.Cpu);
            if (!DeviceDb.IsValidCpu(opt.Cpu))
            {
                error = "不支持的 CPU 内核: " + opt.Cpu + "（支持 cortex-m0/m0plus/m3/m4/m7/m33）";
                return false;
            }

            if (string.IsNullOrEmpty(opt.Fpu)) opt.Fpu = "none";
            opt.Fpu = opt.Fpu.Trim().ToLowerInvariant();
            if (opt.Fpu == "no" || opt.Fpu == "无") opt.Fpu = "none";
            if (!DeviceDb.IsValidFpu(opt.Fpu))
            {
                error = "不支持的 FPU: " + opt.Fpu + "（支持 none / fpv4-sp-d16 / fpv5-sp-d16 / fpv5-d16）";
                return false;
            }
            if (opt.Fpu != "none" && opt.Cpu != "cortex-m4" && opt.Cpu != "cortex-m7")
            {
                error = "只有 Cortex-M4 / M7 支持在界面选择 FPU；" + opt.Cpu + " 请使用 none。";
                return false;
            }
            if (opt.Fpu == "fpv4-sp-d16" && opt.Cpu != "cortex-m4")
            {
                error = "fpv4-sp-d16 仅适用于 Cortex-M4（M7 请用 fpv5-sp-d16 或 fpv5-d16）。";
                return false;
            }
            if (opt.Fpu != "none" && opt.Cpu == "cortex-m4" && opt.Fpu != "fpv4-sp-d16")
            {
                error = "Cortex-M4 仅支持 fpv4-sp-d16 FPU。";
                return false;
            }
            if (opt.Cpu == "cortex-m33" && opt.Fpu != "none")
            {
                error = "Cortex-M33 当前工具链只保留了无 FPU 的库，请将 FPU 设为 none。";
                return false;
            }

            if (string.IsNullOrEmpty(opt.FloatAbi)) opt.FloatAbi = "soft";
            opt.FloatAbi = opt.FloatAbi.Trim().ToLowerInvariant();
            if (!DeviceDb.IsValidFloatAbi(opt.FloatAbi))
            {
                error = "不支持的浮点 ABI: " + opt.FloatAbi + "（支持 soft / softfp / hard）";
                return false;
            }
            if (opt.Fpu == "none") opt.FloatAbi = "soft";

            string o = (opt.Optimize ?? "").Trim();
            if (o.Length == 0) o = "Os";
            if (!o.StartsWith("-")) o = "-" + o;
            string ou = o.ToLowerInvariant();
            if (ou != "-os" && ou != "-o2" && ou != "-o0" && ou != "-og" && ou != "-o3" && ou != "-o1" && ou != "-oz")
            {
                error = "不支持的优化级别: " + opt.Optimize + "（可用 Os / O2 / O0 / Og / O3）";
                return false;
            }
            opt.Optimize = o.Substring(1);

            if (!string.IsNullOrEmpty(opt.Standard))
            {
                string s = opt.Standard.Trim().ToLowerInvariant();
                if (s == "c89" || s == "c90" || s == "c99" || s == "c11" || s == "c17" || s == "c18" || s == "gnu99" || s == "gnu11" || s == "gnu17") opt.Standard = s;
                else { error = "不支持的语言标准: " + opt.Standard; return false; }
            }

            // 内存参数：空的用器件预设补全
            if (string.IsNullOrEmpty(opt.FlashOrigin) || opt.FlashOrigin.Trim().Length == 0)
                opt.FlashOrigin = "0x" + preset.FlashOrigin.ToString("X");
            if (string.IsNullOrEmpty(opt.FlashSize) || opt.FlashSize.Trim().Length == 0)
                opt.FlashSize = "0x" + preset.FlashSize.ToString("X");
            if (string.IsNullOrEmpty(opt.RamOrigin) || opt.RamOrigin.Trim().Length == 0)
                opt.RamOrigin = "0x" + preset.RamOrigin.ToString("X");
            if (string.IsNullOrEmpty(opt.RamSize) || opt.RamSize.Trim().Length == 0)
                opt.RamSize = "0x" + preset.RamSize.ToString("X");

            if (!ValidateAddress(opt.FlashOrigin, "Flash 起始地址", out error)) return false;
            if (!ValidateAddress(opt.FlashSize, "Flash 大小", out error)) return false;
            if (!ValidateAddress(opt.RamOrigin, "RAM 起始地址", out error)) return false;
            if (!ValidateAddress(opt.RamSize, "RAM 大小", out error)) return false;
            if (ParseNum(opt.FlashSize) <= 0) { error = "Flash 大小必须大于 0。"; return false; }
            if (ParseNum(opt.RamSize) <= 0) { error = "RAM 大小必须大于 0。"; return false; }
            if (!ValidateAddress(opt.StackSize, "栈保留大小", out error)) return false;
            if (!ValidateAddress(opt.HeapSize, "堆保留大小", out error)) return false;

            if (string.IsNullOrEmpty(opt.Define) || opt.Define.Trim().Length == 0)
            {
                if (preset != null) opt.Define = preset.Define;
            }
            if (string.IsNullOrEmpty(opt.DeviceHeader) || opt.DeviceHeader.Trim().Length == 0)
            {
                if (preset != null) opt.DeviceHeader = preset.Header;
            }
            if (opt.DeviceHeader != null)
            {
                string h = opt.DeviceHeader.Trim();
                if (h.Equals("none", StringComparison.OrdinalIgnoreCase) || h == "-") opt.DeviceHeader = "";
                else opt.DeviceHeader = h;
            }

            if (!opt.AutoLinkerScript && (string.IsNullOrEmpty(opt.LinkerScript) || opt.LinkerScript.Trim().Length == 0))
            {
                error = "关闭自动生成链接脚本时，必须指定自定义 .ld 文件。";
                return false;
            }
            if (!opt.AutoStartup && File.Exists(opt.StartupFile ?? "") == false && (opt.StartupFile ?? "").Trim().Length > 0)
            {
                error = "指定的启动文件不存在: " + opt.StartupFile;
                return false;
            }

            opt.IrqCount = Math.Max(0, opt.IrqCount);
            return true;
        }

        private static bool ValidateAddress(string s, string label, out string error)
        {
            error = null;
            if (string.IsNullOrEmpty(s) || s.Trim().Length == 0) return true;
            long v;
            if (!IntelHex.TryParseNumber(s, out v))
            {
                error = label + " 不是合法数字: " + s + "（可用十进制或 0x 十六进制）";
                return false;
            }
            return true;
        }

        private static long ParseNum(string s)
        {
            long v;
            if (IntelHex.TryParseNumber(s, out v)) return v;
            return 0;
        }

        private void AddCpuArgs(List<string> args, BuildOptions opt)
        {
            args.Add("-mcpu=" + opt.Cpu);
            args.Add("-mthumb");
            if (!string.IsNullOrEmpty(opt.Fpu) && opt.Fpu != "none")
            {
                args.Add("-mfpu=" + opt.Fpu);
                args.Add("-mfloat-abi=" + opt.FloatAbi);
            }
            else
            {
                args.Add("-mfloat-abi=soft");
            }
        }

        private void AddCompileArgs(List<string> args, BuildOptions opt, List<string> sourceDirs)
        {
            AddCpuArgs(args, opt);
            args.Add("-" + opt.Optimize);
            args.Add("-ffunction-sections");
            args.Add("-fdata-sections");
            args.Add("-Wall");
            args.Add("-fno-common");
            if (!string.IsNullOrEmpty(opt.Standard))
            {
                args.Add("-std=" + opt.Standard);
            }

            // -D 定义
            if (!string.IsNullOrEmpty(opt.Define))
            {
                string d = opt.Define.Trim();
                // 允许 "STM32F103xB" 或 "A=1 B=2" 形式
                foreach (string tok in d.Split(new char[] { ' ', ';', ',' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    string t = tok.Trim();
                    if (t.Length == 0) continue;
                    args.Add("-D" + t);
                }
            }

            // 包含目录：用户目录 -> 源文件目录 -> CMSIS 头文件目录
            foreach (string d in opt.IncludeDirs)
            {
                if (string.IsNullOrEmpty(d) || d.Trim().Length == 0) continue;
                args.Add("-I");
                args.Add(Path.GetFullPath(d.Trim()));
            }
            foreach (string d in sourceDirs)
            {
                args.Add("-I");
                args.Add(Path.GetFullPath(d));
            }
            if (!string.IsNullOrEmpty(cmsisIncDir))
            {
                args.Add("-I");
                args.Add(cmsisIncDir);
            }
            else
            {
                log.AppendLine("[警告] 未找到内置 CMSIS 头文件目录 tools\\cmsis\\include，请自行用 -I 指定头文件目录");
            }
        }

        private string FindDeviceHeader(BuildOptions opt)
        {
            string name = opt.DeviceHeader;
            if (string.IsNullOrEmpty(name)) return null;
            List<string> dirs = new List<string>();
            if (!string.IsNullOrEmpty(cmsisIncDir)) dirs.Add(cmsisIncDir);
            foreach (string d in opt.IncludeDirs)
            {
                if (!string.IsNullOrEmpty(d) && d.Trim().Length > 0) dirs.Add(Path.GetFullPath(d.Trim()));
            }
            foreach (string f in opt.SourceFiles)
            {
                string d = Path.GetDirectoryName(f);
                if (!string.IsNullOrEmpty(d) && !dirs.Contains(d)) dirs.Add(d);
            }
            string n = name.Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar);
            if (Path.IsPathRooted(n) && File.Exists(n)) return Path.GetFullPath(n);
            foreach (string d in dirs)
            {
                try
                {
                    string p = Path.Combine(d, n);
                    if (File.Exists(p)) return Path.GetFullPath(p);
                }
                catch { }
            }
            return null;
        }

        private List<string> SplitArgs(string s)
        {
            List<string> list = new List<string>();
            if (string.IsNullOrEmpty(s)) return list;
            StringBuilder cur = new StringBuilder();
            bool inQuote = false;
            foreach (char c in s)
            {
                if (c == '"') { inQuote = !inQuote; continue; }
                if (char.IsWhiteSpace(c) && !inQuote)
                {
                    if (cur.Length > 0) { list.Add(cur.ToString()); cur.Length = 0; }
                    continue;
                }
                cur.Append(c);
            }
            if (cur.Length > 0) list.Add(cur.ToString());
            return list;
        }

        private bool RunTool(string exe, List<string> args, string workDir, out int exitCode, out string output)
        {
            exitCode = -1;
            output = "";
            ProcessStartInfo psi = new ProcessStartInfo();
            psi.FileName = exe;
            psi.Arguments = JoinArgs(args);
            psi.WorkingDirectory = workDir;
            psi.UseShellExecute = false;
            psi.CreateNoWindow = true;
            psi.RedirectStandardOutput = true;
            psi.RedirectStandardError = true;
            psi.StandardOutputEncoding = new UTF8Encoding(false);
            psi.StandardErrorEncoding = new UTF8Encoding(false);

            string path = Environment.GetEnvironmentVariable("PATH") ?? "";
            bool changedPath = false;
            bool has = false;
            foreach (string p in path.Split(';'))
            {
                if (string.Equals(p.Trim().Trim('"'), toolBinDir, StringComparison.OrdinalIgnoreCase)) { has = true; break; }
            }
            if (!has)
            {
                Environment.SetEnvironmentVariable("PATH", toolBinDir + ";" + path);
                changedPath = true;
            }

            StringBuilder sb = new StringBuilder();
            try
            {
                using (Process p = new Process())
                {
                    p.StartInfo = psi;
                    p.OutputDataReceived += delegate(object sender, DataReceivedEventArgs e)
                    {
                        if (e.Data != null) lock (sb) sb.AppendLine(e.Data);
                    };
                    p.ErrorDataReceived += delegate(object sender, DataReceivedEventArgs e)
                    {
                        if (e.Data != null) lock (sb) sb.AppendLine(e.Data);
                    };
                    p.Start();
                    p.BeginOutputReadLine();
                    p.BeginErrorReadLine();
                    p.WaitForExit();
                    exitCode = p.ExitCode;
                }
            }
            catch (Exception ex)
            {
                output = "无法运行 " + exe + ": " + ex.Message;
                return false;
            }
            finally
            {
                if (changedPath) Environment.SetEnvironmentVariable("PATH", path);
            }
            output = sb.ToString();
            return true;
        }

        private static string JoinArgs(List<string> args)
        {
            StringBuilder sb = new StringBuilder();
            foreach (string a in args)
            {
                if (sb.Length > 0) sb.Append(' ');
                if (a.Length > 0 && (a.IndexOf(' ') >= 0 || a.IndexOf('\t') >= 0 || a.IndexOf('"') >= 0))
                {
                    sb.Append('"').Append(a.Replace("\"", "\\\"")).Append('"');
                }
                else sb.Append(a);
            }
            return sb.ToString();
        }

        private void AppendOutput(string output, string origPath, string transformedPath)
        {
            if (string.IsNullOrEmpty(output)) return;
            string text = output;
            if (!string.IsNullOrEmpty(transformedPath) && !string.IsNullOrEmpty(origPath))
            {
                text = text.Replace(transformedPath, origPath);
                text = text.Replace(transformedPath.Replace('\\', '/'), origPath.Replace('\\', '/'));
            }
            string[] lines = text.Replace("\r\n", "\n").Split('\n');
            foreach (string line in lines)
            {
                string l = line.TrimEnd();
                if (l.Length == 0) continue;
                log.AppendLine(l);
            }
        }

        private void ParseMemoryUsage(string text, BuildResult result)
        {
            if (string.IsNullOrEmpty(text)) return;
            StringBuilder sb = new StringBuilder();
            foreach (string raw in text.Replace("\r\n", "\n").Split('\n'))
            {
                string line = raw.Trim();
                Match m = Regex.Match(line, @"^(FLASH|RAM)\s*:\s*(\d+)\s*B\s+(\d+)\s*(KB|B)\s+([\d.]+)%");
                if (m.Success)
                {
                    long used = long.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
                    long total = long.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture);
                    if (m.Groups[4].Value == "KB") total *= 1024;
                    string flag = m.Groups[1].Value;
                    if (flag == "FLASH")
                    {
                        result.FlashUsed = used;
                        result.FlashSize = total;
                    }
                    else
                    {
                        result.RamUsed = used;
                        result.RamSize = total;
                    }
                    if (sb.Length > 0) sb.Append("；");
                    sb.Append(flag + " " + used + "/" + total + " B (" + m.Groups[5].Value + "%)");
                }
            }
            result.MemorySummary = sb.ToString();
        }

        private void ParseSize(string text, BuildResult result)
        {
            if (string.IsNullOrEmpty(text)) return;
            foreach (string raw in text.Replace("\r\n", "\n").Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0) continue;
                if (line.StartsWith("text", StringComparison.OrdinalIgnoreCase)) continue;
                string[] parts = line.Split(new char[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length < 3) continue;
                long a, b, c;
                if (long.TryParse(parts[0], out a) && long.TryParse(parts[1], out b) && long.TryParse(parts[2], out c))
                {
                    result.CodeSize = a;
                    result.DataSize = b;
                    result.BssSize = c;
                    break;
                }
            }
        }
    }
}
