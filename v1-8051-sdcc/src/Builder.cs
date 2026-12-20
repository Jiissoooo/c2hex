using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace C2Hex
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
        public string DeviceHeader = "8051.h";
        public string MemoryModel = "small";
        public string CodeSize = "";
        public string CodeLoc = "";
        public string IramSize = "";
        public string XramSize = "";
        public string Optimize = "size";
        public bool StackAuto = false;
        public bool KeilCompat = true;
        public bool GenerateBin = false;
        public string Standard = "";
        public string ExtraArgs = "";
        public List<string> IncludeDirs = new List<string>();
        public string SdccPath = "";
    }

    public class BuildResult
    {
        public BuildStatus Status = BuildStatus.InternalError;
        public string Message = "";
        public string Log = "";
        public string HexPath = "";
        public string BinPath = "";
        public string BuildDir = "";
        public string MemorySummary = "";
    }

    public class Builder
    {
        private static readonly Dictionary<string, string> CompatAlias = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "reg51.h", "8051.h" },
            { "reg52.h", "8052.h" },
            { "regx51.h", "8051.h" },
            { "regx52.h", "8052.h" },
            { "at89c51.h", "at89x51.h" },
            { "at89c52.h", "at89x52.h" },
            { "stc89c51.h", "stc89.h" },
            { "stc89c52.h", "stc89.h" },
            { "stc89c52rc.h", "stc89.h" },
            { "stc89c5xrc.h", "stc89.h" },
            { "stc89le52.h", "stc89.h" },
            { "stc12c5a60s2.h", "stc12.h" },
            { "stc12c5201ad.h", "stc12.h" },
            { "stc12c5410ad.h", "stc12.h" },
            { "stc11f02e.h", "stc12.h" },
            { "stc10f04xe.h", "stc12.h" },
            { "at89s52.h", "at89s8253.h" },
            { "at89s51.h", "at89s8253.h" }
        };

        private static readonly string[] CompatHeaderNames =
        {
            "reg51.h", "reg52.h", "regx51.h", "regx52.h", "at89c51.h", "at89c52.h",
            "stc89c51.h", "stc89c52.h", "stc89c52rc.h", "stc89c5xrc.h", "stc89le52.h",
            "stc12c5a60s2.h", "stc12c5201ad.h", "stc12c5410ad.h", "stc11f02e.h", "stc10f04xe.h"
        };

        private const string IntrinsHeader = @"#ifndef _C2HEX_INTRINS_H_
#define _C2HEX_INTRINS_H_
/* c2hex 提供的 Keil intrins.h 兼容实现（基于 SDCC） */
#define _nop_() __asm nop __endasm
#define _testbit_(bit_addr) ((bit_addr) != 0 ? (bit_addr) = 0, 1 : 0)
static inline unsigned char _crol_(unsigned char __v, unsigned char __n)
{
    __n &= 7U;
    return (unsigned char)((__v << __n) | (__v >> ((8U - __n) & 7U)));
}
static inline unsigned char _cror_(unsigned char __v, unsigned char __n)
{
    __n &= 7U;
    return (unsigned char)((__v >> __n) | (__v << ((8U - __n) & 7U)));
}
static inline unsigned int _irol_(unsigned int __v, unsigned char __n)
{
    __n &= 15U;
    return (unsigned int)((__v << __n) | (__v >> ((16U - __n) & 15U)));
}
static inline unsigned int _iror_(unsigned int __v, unsigned char __n)
{
    __n &= 15U;
    return (unsigned int)((__v >> __n) | (__v << ((16U - __n) & 15U)));
}
static inline unsigned long _lrol_(unsigned long __v, unsigned char __n)
{
    __n &= 31U;
    return (__v << __n) | (__v >> ((32U - __n) & 31U));
}
static inline unsigned long _lror_(unsigned long __v, unsigned char __n)
{
    __n &= 31U;
    return (__v >> __n) | (__v << ((32U - __n) & 31U));
}
#endif
";

        private const string AbsaccHeader = @"#ifndef _C2HEX_ABSACC_H_
#define _C2HEX_ABSACC_H_
/* c2hex 提供的 Keil absacc.h 兼容定义 */
#define CBYTE ((unsigned char volatile __code  *) 0)
#define DBYTE ((unsigned char volatile __data  *) 0)
#define PBYTE ((unsigned char volatile __pdata *) 0)
#define XBYTE ((unsigned char volatile __xdata *) 0)
#define CWORD ((unsigned int  volatile __code  *) 0)
#define DWORD ((unsigned int  volatile __data  *) 0)
#define PWORD ((unsigned int  volatile __pdata *) 0)
#define XWORD ((unsigned int  volatile __xdata *) 0)
#endif
";

        private string sdccExe;
        private string sdccBinDir;
        private string sdccIncDir;
        private string sdccMcs51IncDir;
        private string compatDir;
        private string buildDir;
        private StringBuilder log = new StringBuilder();

        public static string ExeDir()
        {
            string loc = System.Reflection.Assembly.GetExecutingAssembly().Location;
            return Path.GetDirectoryName(loc);
        }

        private static string AppBaseDir()
        {
            string d = ExeDir();
            string cur = d;
            for (int i = 0; i < 4 && !string.IsNullOrEmpty(cur); i++)
            {
                if (File.Exists(Path.Combine(cur, "tools", "sdcc", "app", "bin", "sdcc.exe"))) return cur;
                DirectoryInfo di = new DirectoryInfo(cur);
                if (di.Parent == null) break;
                cur = di.Parent.FullName;
            }
            return d;
        }

        private static bool IsSdccDir(string binDir)
        {
            return File.Exists(Path.Combine(binDir, "sdcc.exe")) && File.Exists(Path.Combine(binDir, "packihx.exe"));
        }

        public bool LocateSdcc(BuildOptions opt, out string error)
        {
            error = null;
            List<string> candidates = new List<string>();

            if (!string.IsNullOrEmpty(opt.SdccPath))
            {
                string p = opt.SdccPath.Trim().Trim('"');
                if (Directory.Exists(p)) candidates.Add(Path.Combine(p, "sdcc.exe"));
                else candidates.Add(p);
            }

            string env = Environment.GetEnvironmentVariable("C2HEX_SDCC");
            if (!string.IsNullOrEmpty(env) && env.Trim().Length > 0)
            {
                string p = env.Trim().Trim('"');
                if (Directory.Exists(p)) candidates.Add(Path.Combine(p, "sdcc.exe"));
                else candidates.Add(p);
            }

            // 1) 程序旁边的 tools\sdcc\app\bin
            string baseDir = AppBaseDir();
            candidates.Add(Path.Combine(baseDir, "tools", "sdcc", "app", "bin", "sdcc.exe"));
            // 2) PATH 中的 sdcc
            string envPath = Environment.GetEnvironmentVariable("PATH");
            if (!string.IsNullOrEmpty(envPath))
            {
                foreach (string piece in envPath.Split(';'))
                {
                    string d = piece.Trim().Trim('"');
                    if (d.Length == 0) continue;
                    try { candidates.Add(Path.Combine(d, "sdcc.exe")); } catch { }
                }
            }

            foreach (string exe in candidates)
            {
                string dir;
                try { dir = Path.GetDirectoryName(Path.GetFullPath(exe)); } catch { continue; }
                if (dir != null && IsSdccDir(dir))
                {
                    sdccExe = Path.Combine(dir, "sdcc.exe");
                    sdccBinDir = dir;
                    sdccIncDir = Path.GetFullPath(Path.Combine(dir, "..", "include"));
                    sdccMcs51IncDir = Path.Combine(sdccIncDir, "mcs51");
                    return true;
                }
            }

            error = "未找到 SDCC 工具链。请确认 " + Path.Combine(baseDir, "tools", "sdcc", "app", "bin", "sdcc.exe") +
                    " 存在，或把 SDCC 的 bin 目录加入 PATH，或设置环境变量 C2HEX_SDCC 指向 sdcc.exe。";
            return false;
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

                if (!LocateSdcc(opt, out error))
                {
                    result.Status = BuildStatus.ToolNotFound;
                    result.Message = error;
                    result.Log = error;
                    return result;
                }

                string outDir = Path.GetDirectoryName(opt.OutputPath);
                if (string.IsNullOrEmpty(outDir)) outDir = Directory.GetCurrentDirectory();
                Directory.CreateDirectory(outDir);

                buildDir = Path.Combine(outDir, ".c2hex_build");
                result.BuildDir = buildDir;

                PrepareDirs(buildDir);

                // 解析设备头文件与各源文件 include 的 SFR 定义，用于 sbit -> bit address 换算
                SfrTable sfr = CollectSfrTable(opt);

                // 转换并编译每个源文件
                List<string> relFiles = new List<string>();
                List<string> transformedFiles = new List<string>();
                List<string> sourceDirs = new List<string>();
                foreach (string f in opt.SourceFiles)
                {
                    string dir = Path.GetDirectoryName(f);
                    if (!string.IsNullOrEmpty(dir) && !sourceDirs.Contains(dir)) sourceDirs.Add(dir);
                }

                for (int i = 0; i < opt.SourceFiles.Count; i++)
                {
                    string src = opt.SourceFiles[i];
                    string trName = "src_" + i.ToString() + ".c";
                    string trPath = Path.Combine(buildDir, trName);
                    transformedFiles.Add(trPath);

                    Encoding enc;
                    string text;
                    try { text = SourceText.ReadAllText(src, out enc); }
                    catch (Exception ex)
                    {
                        result.Status = BuildStatus.CompileError;
                        result.Message = "无法读取源文件: " + src + " (" + ex.Message + ")";
                        result.Log = log.ToString();
                        return result;
                    }

                    TransformContext ctx = new TransformContext();
                    ctx.Sfr = sfr;
                    ctx.FilePath = src;
                    ctx.KeilCompat = opt.KeilCompat;
                    ctx.MapAngleInclude = MapAngleInclude;

                    string transformed;
                    try { transformed = KeilCompat.Transform(text, ctx); }
                    catch (C2HexException ex)
                    {
                        result.Status = BuildStatus.CompileError;
                        result.Message = ex.Message;
                        log.AppendLine(ex.Message);
                        result.Log = log.ToString();
                        return result;
                    }

                    WriteTextPreservingLines(trPath, transformed, enc);

                    List<string> args = new List<string>();
                    args.Add("-c");
                    AddCommonCompileArgs(args, opt, sourceDirs);
                    args.Add("-o");
                    args.Add(Path.Combine(buildDir, "src_" + i.ToString() + ".rel"));
                    args.Add(trPath);

                    log.AppendLine("== 编译 " + Path.GetFileName(src) + " ==");
                    int code;
                    string output;
                    if (!RunTool(sdccExe, args, buildDir, out code, out output))
                    {
                        result.Status = BuildStatus.InternalError;
                        result.Message = "启动 sdcc.exe 失败";
                        result.Log = log.ToString();
                        return result;
                    }
                    AppendOutput(output, src, trPath);
                    if (code != 0)
                    {
                        result.Status = BuildStatus.CompileError;
                        result.Message = "编译失败: " + Path.GetFileName(src) + "（退出码 " + code + "）";
                        result.Log = log.ToString();
                        return result;
                    }
                    relFiles.Add(Path.Combine(buildDir, "src_" + i.ToString() + ".rel"));
                }

                // 生成原始 ihx
                string rawIhx = Path.Combine(buildDir, "out.ihx");
                List<string> linkArgs = new List<string>();
                linkArgs.Add("-o");
                linkArgs.Add(rawIhx);
                AddLinkArgs(linkArgs, opt);
                foreach (string r in relFiles) linkArgs.Add(r);
                linkArgs.AddRange(SplitArgs(opt.ExtraArgs));

                log.AppendLine("== 链接 ==");
                int lcode;
                string lout;
                if (!RunTool(sdccExe, linkArgs, buildDir, out lcode, out lout))
                {
                    result.Status = BuildStatus.InternalError;
                    result.Message = "启动 sdcc.exe 失败";
                    result.Log = log.ToString();
                    return result;
                }
                AppendOutput(lout, null, null);
                if (lcode != 0 || !File.Exists(rawIhx))
                {
                    result.Status = BuildStatus.CompileError;
                    result.Message = "链接失败（退出码 " + lcode + "）。常见原因：Flash/RAM 容量设置不够、设备头文件与 SFR 地址冲突、未定义函数。";
                    result.Log = log.ToString();
                    return result;
                }

                // packihx 规范化成标准 Intel HEX（16 字节/行）
                string packedText;
                if (TryPackIhx(rawIhx, out packedText))
                {
                    WriteTextPreservingLines(opt.OutputPath, packedText, new UTF8Encoding(false));
                }
                else
                {
                    File.Copy(rawIhx, opt.OutputPath, true);
                }
                result.HexPath = opt.OutputPath;

                // 验证输出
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

                // 可选 .bin
                if (opt.GenerateBin)
                {
                    string makebin = Path.Combine(sdccBinDir, "makebin.exe");
                    string binPath = Path.ChangeExtension(opt.OutputPath, ".bin");
                    if (File.Exists(makebin))
                    {
                        List<string> binArgs = new List<string>();
                        binArgs.Add("-p");
                        binArgs.Add(rawIhx);
                        binArgs.Add(binPath);
                        int bcode;
                        string bout;
                        if (RunTool(makebin, binArgs, buildDir, out bcode, out bout) && bcode == 0 && File.Exists(binPath))
                        {
                            result.BinPath = binPath;
                            log.AppendLine("BIN: " + Path.GetFileName(binPath) + " (" + new FileInfo(binPath).Length + " 字节)");
                        }
                        else
                        {
                            log.AppendLine("[警告] 生成 BIN 失败");
                        }
                    }
                    else
                    {
                        log.AppendLine("[警告] 找不到 makebin.exe，跳过 BIN 生成");
                    }
                }

                // 内存使用
                string memPath = Path.Combine(buildDir, "out.mem");
                if (File.Exists(memPath))
                {
                    result.MemorySummary = SummarizeMem(File.ReadAllLines(memPath, Encoding.ASCII));
                    if (result.MemorySummary.Length > 0)
                    {
                        log.AppendLine("资源使用: " + result.MemorySummary);
                    }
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
                error = "请至少添加一个 .c 源文件。";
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
                error = "请至少添加一个 .c 源文件。";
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

            string model = (opt.MemoryModel ?? "").Trim().ToLowerInvariant();
            if (model != "small" && model != "medium" && model != "large" && model != "huge")
            {
                error = "存储模式必须是 small / medium / large / huge。";
                return false;
            }
            opt.MemoryModel = model;

            string opt2 = (opt.Optimize ?? "").Trim().ToLowerInvariant();
            if (opt2 != "" && opt2 != "size" && opt2 != "speed")
            {
                error = "优化选项必须是 size / speed / 空。";
                return false;
            }
            opt.Optimize = opt2;

            if (!ValidateNumberOpt(opt.CodeSize, "代码大小", out error)) return false;
            if (!ValidateNumberOpt(opt.CodeLoc, "代码起始地址", out error)) return false;
            if (!ValidateNumberOpt(opt.IramSize, "内部 RAM 大小", out error)) return false;
            if (!ValidateNumberOpt(opt.XramSize, "外部 RAM 大小", out error)) return false;

            return true;
        }

        private static bool ValidateNumberOpt(string s, string label, out string error)
        {
            error = null;
            if (string.IsNullOrEmpty(s) || s.Trim().Length == 0) return true;
            int v;
            if (!IntelHex.TryParseNumber(s, out v))
            {
                error = label + " 不是合法数字: " + s + "（可用十进制或 0x 十六进制）";
                return false;
            }
            if (v < 0 || v > 0xFFFFFF)
            {
                error = label + " 超出范围: " + s;
                return false;
            }
            return true;
        }

        private void PrepareDirs(string bdir)
        {
            if (Directory.Exists(bdir))
            {
                try { Directory.Delete(bdir, true); } catch { }
            }
            Directory.CreateDirectory(bdir);

            compatDir = Path.Combine(bdir, "compat");
            Directory.CreateDirectory(compatDir);

            foreach (string alias in CompatAlias.Keys)
            {
                string target = CompatAlias[alias];
                string content = "#ifndef _C2HEX_COMPAT_" + alias.Replace(".", "_").Replace("-", "_").ToUpperInvariant() + "_\r\n" +
                                 "#define _C2HEX_COMPAT_" + alias.Replace(".", "_").Replace("-", "_").ToUpperInvariant() + "_\r\n" +
                                 "/* c2hex 兼容头文件 */\r\n" +
                                 "#include <" + target + ">\r\n" +
                                 "#endif\r\n";
                File.WriteAllText(Path.Combine(compatDir, alias), content, new UTF8Encoding(false));
            }
            File.WriteAllText(Path.Combine(compatDir, "intrins.h"), IntrinsHeader, new UTF8Encoding(false));
            File.WriteAllText(Path.Combine(compatDir, "absacc.h"), AbsaccHeader, new UTF8Encoding(false));
        }

        private void WriteTextPreservingLines(string path, string text, Encoding enc)
        {
            // 统一成原编码；UTF-16 源已由 SourceText 转为 UTF-8 文本，enc 已返回 UTF-8
            File.WriteAllText(path, text, enc);
        }

        private void AddCommonCompileArgs(List<string> args, BuildOptions opt, List<string> sourceDirs)
        {
            args.Add("-mmcs51");
            args.Add("--model-" + opt.MemoryModel);
            if (opt.Optimize == "size") args.Add("--opt-code-size");
            else if (opt.Optimize == "speed") args.Add("--opt-code-speed");
            if (opt.StackAuto) args.Add("--stack-auto");
            // Keil C51 中 code 空间的变量本来就只读（放在 Flash），
            // 打开 --fconst-code 让 SDCC 把它当作 const，可消除 warning 356。
            if (opt.KeilCompat) args.Add("--fconst-code");

            if (!string.IsNullOrEmpty(opt.Standard))
            {
                args.Add("--std=" + opt.Standard);
            }

            // 包含目录顺序：用户目录 -> 源文件目录 -> 兼容头文件目录（避免覆盖用户自己的头文件）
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
            args.Add("-I");
            args.Add(compatDir);

            if (!string.IsNullOrEmpty(opt.DeviceHeader) && opt.DeviceHeader.Trim().Length > 0)
            {
                args.Add("--include");
                args.Add(opt.DeviceHeader.Trim());
            }
        }

        private void AddLinkArgs(List<string> args, BuildOptions opt)
        {
            args.Add("-mmcs51");
            args.Add("--model-" + opt.MemoryModel);
            if (opt.StackAuto) args.Add("--stack-auto");
            AddNumericOpt(args, "--code-size", opt.CodeSize);
            AddNumericOpt(args, "--code-loc", opt.CodeLoc);
            AddNumericOpt(args, "--iram-size", opt.IramSize);
            AddNumericOpt(args, "--xram-size", opt.XramSize);
        }

        private static string MapAngleInclude(string lowerName)
        {
            string target;
            if (CompatAlias.TryGetValue(lowerName, out target)) return target;
            return null;
        }

        private static void AddNumericOpt(List<string> args, string flag, string value)
        {
            if (string.IsNullOrEmpty(value) || value.Trim().Length == 0) return;
            int v;
            if (IntelHex.TryParseNumber(value, out v))
            {
                args.Add(flag);
                args.Add(v.ToString(CultureInfo.InvariantCulture));
            }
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
            psi.StandardOutputEncoding = Encoding.GetEncoding(936);
            psi.StandardErrorEncoding = Encoding.GetEncoding(936);

            // SDCC 的 sdcpp 通过 COMPILER_PATH 查找 cc1（Windows 上 cc1 / cc1.exe 都能被找到）。
            // 兼容旧版 SDCC：如果 COMPILER_PATH 不生效，再临时把 SDCC 的 bin 加到 PATH。
            // 注意：.NET Framework 的 ProcessStartInfo.EnvironmentVariables 在环境变量存在
            // 仅大小写不同的重名项（如 NO_PROXY / no_proxy）时会抛异常，所以这里不碰那个集合，
            // 而是临时修改当前进程的环境变量，启动完成后再恢复。
            string oldCompilerPath = Environment.GetEnvironmentVariable("COMPILER_PATH");
            bool changedCompilerPath = false;
            if (!string.IsNullOrEmpty(oldCompilerPath))
            {
                bool cpHas = false;
                foreach (string p in oldCompilerPath.Split(';'))
                {
                    if (string.Equals(p.Trim().Trim('"'), sdccBinDir, StringComparison.OrdinalIgnoreCase)) { cpHas = true; break; }
                }
                if (!cpHas)
                {
                    Environment.SetEnvironmentVariable("COMPILER_PATH", sdccBinDir + ";" + oldCompilerPath);
                    changedCompilerPath = true;
                }
            }
            else
            {
                Environment.SetEnvironmentVariable("COMPILER_PATH", sdccBinDir);
                changedCompilerPath = true;
            }

            string path = Environment.GetEnvironmentVariable("PATH") ?? "";
            bool changedPath = false;
            string[] parts = path.Split(';');
            bool has = false;
            foreach (string p in parts)
            {
                if (string.Equals(p.Trim().Trim('"'), sdccBinDir, StringComparison.OrdinalIgnoreCase)) { has = true; break; }
            }
            if (!has)
            {
                Environment.SetEnvironmentVariable("PATH", sdccBinDir + ";" + path);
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
                if (changedCompilerPath)
                {
                    try { Environment.SetEnvironmentVariable("COMPILER_PATH", oldCompilerPath); } catch { }
                }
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
                else
                {
                    sb.Append(a);
                }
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
                // SDCC 某些消息里会把 Windows 路径写成正斜杠形式
                string tp2 = transformedPath.Replace('\\', '/');
                string op2 = origPath.Replace('\\', '/');
                text = text.Replace(tp2, op2);
            }
            // 去掉空行，保持日志紧凑
            string[] lines = text.Replace("\r\n", "\n").Split('\n');
            foreach (string line in lines)
            {
                string l = line.TrimEnd();
                if (l.Length == 0) continue;
                log.AppendLine(l);
            }
        }

        private bool TryPackIhx(string rawIhx, out string packed)
        {
            packed = null;
            string packihx = Path.Combine(sdccBinDir, "packihx.exe");
            if (!File.Exists(packihx)) return false;
            ProcessStartInfo psi = new ProcessStartInfo();
            psi.FileName = packihx;
            psi.Arguments = JoinArgs(new List<string> { rawIhx });
            psi.UseShellExecute = false;
            psi.CreateNoWindow = true;
            psi.RedirectStandardOutput = true;
            psi.RedirectStandardError = true;
            psi.StandardOutputEncoding = Encoding.ASCII;
            psi.StandardErrorEncoding = Encoding.GetEncoding(936);
            try
            {
                using (Process p = new Process())
                {
                    p.StartInfo = psi;
                    p.Start();
                    string stdout = p.StandardOutput.ReadToEnd();
                    string stderr = p.StandardError.ReadToEnd();
                    p.WaitForExit();
                    if (p.ExitCode != 0) return false;
                    if (!string.IsNullOrEmpty(stderr)) log.AppendLine(stderr.Trim());
                    if (stdout.IndexOf(':') < 0) return false;
                    packed = stdout;
                    return true;
                }
            }
            catch
            {
                return false;
            }
        }

        private string SummarizeMem(string[] lines)
        {
            string rom = "";
            string stack = "";
            foreach (string line in lines)
            {
                if (line.IndexOf("ROM/EPROM/FLASH", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    rom = Regex.Replace(line.Trim(), @"\s+", " ");
                }
                if (line.IndexOf("Stack starts at", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    stack = line.Trim();
                }
            }
            StringBuilder sb = new StringBuilder();
            if (rom.Length > 0) sb.Append(rom);
            if (stack.Length > 0)
            {
                if (sb.Length > 0) sb.Append("；");
                sb.Append(stack);
            }
            return sb.ToString();
        }

        // ---------- SFR 表收集 ----------

        private List<string> HeaderSearchDirs(BuildOptions opt)
        {
            List<string> dirs = new List<string>();
            foreach (string d in opt.IncludeDirs)
            {
                if (!string.IsNullOrEmpty(d) && d.Trim().Length > 0) dirs.Add(Path.GetFullPath(d.Trim()));
            }
            foreach (string f in opt.SourceFiles)
            {
                string d = Path.GetDirectoryName(f);
                if (!string.IsNullOrEmpty(d) && !dirs.Contains(d)) dirs.Add(d);
            }
            dirs.Add(compatDir);
            dirs.Add(sdccIncDir);
            dirs.Add(sdccMcs51IncDir);
            return dirs;
        }

        private SfrTable CollectSfrTable(BuildOptions opt)
        {
            SfrTable table = new SfrTable();
            List<string> searchDirs = HeaderSearchDirs(opt);
            HashSet<string> visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            // 预包含的设备头文件
            if (!string.IsNullOrEmpty(opt.DeviceHeader))
            {
                string hf = FindHeader(opt.DeviceHeader.Trim(), searchDirs);
                if (hf != null) LoadHeaderRecursive(hf, table, searchDirs, visited, 0);
            }

            foreach (string f in opt.SourceFiles)
            {
                Encoding enc;
                string text;
                try { text = SourceText.ReadAllText(f, out enc); } catch { continue; }
                foreach (IncludeRef inc in KeilCompat.ExtractIncludes(text))
                {
                    string hf = FindHeader(inc.Name, searchDirs);
                    if (hf != null) LoadHeaderRecursive(hf, table, searchDirs, visited, 0);
                }
            }
            return table;
        }

        private string FindHeader(string name, List<string> searchDirs)
        {
            if (string.IsNullOrEmpty(name)) return null;
            string n = name.Trim().Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar);
            if (Path.IsPathRooted(n) && File.Exists(n)) return Path.GetFullPath(n);
            foreach (string d in searchDirs)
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

        private void LoadHeaderRecursive(string headerPath, SfrTable table, List<string> searchDirs, HashSet<string> visited, int depth)
        {
            if (depth > 4) return;
            string key;
            try { key = Path.GetFullPath(headerPath); } catch { return; }
            if (!visited.Add(key)) return;

            string text;
            try { text = File.ReadAllText(headerPath, Encoding.ASCII); }
            catch { return; }
            table.LoadFromHeaderText(text);

            try
            {
                string dir = Path.GetDirectoryName(key);
                List<string> dirs = new List<string>();
                if (!string.IsNullOrEmpty(dir)) dirs.Add(dir);
                dirs.AddRange(searchDirs);
                List<IncludeRef> incs = KeilCompat.ExtractIncludes(text);
                foreach (IncludeRef inc in incs)
                {
                    string hf = FindHeader(inc.Name, dirs);
                    if (hf != null) LoadHeaderRecursive(hf, table, dirs, visited, depth + 1);
                }
            }
            catch { }
        }
    }
}
