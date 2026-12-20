using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace C2Hex
{
    /// <summary>命令行入口：c2hex.exe [选项] 源文件1.c [源文件2.c ...]</summary>
    public static class Cli
    {
        public static int Run(string[] args)
        {
            try
            {
                Console.OutputEncoding = Encoding.UTF8;
            }
            catch { }

            if (args == null || args.Length == 0)
            {
                PrintUsage();
                return 2;
            }

            BuildOptions opt = new BuildOptions();
            List<string> sources = new List<string>();
            bool showHelp = false;
            string parseError = null;

            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i];
                string lower = a.ToLowerInvariant();
                string inlineValue = null;
                int eq = a.IndexOf('=');
                if (a.StartsWith("-") && eq > 0)
                {
                    inlineValue = a.Substring(eq + 1);
                    lower = a.Substring(0, eq).ToLowerInvariant();
                }

                if (lower == "-h" || lower == "--help" || lower == "/?")
                {
                    showHelp = true;
                    continue;
                }
                else if (lower == "-o" || lower == "--output")
                {
                    string v = inlineValue ?? NextValue(args, ref i);
                    if (v == null) { parseError = "缺少 -o 的参数"; break; }
                    opt.OutputPath = v;
                }
                else if (lower == "--device" || lower == "-d")
                {
                    string v = inlineValue ?? NextValue(args, ref i);
                    if (v == null) { parseError = "缺少 --device 的参数"; break; }
                    opt.DeviceHeader = v;
                }
                else if (lower == "--model" || lower == "-m")
                {
                    string v = inlineValue ?? NextValue(args, ref i);
                    if (v == null) { parseError = "缺少 --model 的参数"; break; }
                    opt.MemoryModel = v;
                }
                else if (lower == "--code-size")
                {
                    string v = inlineValue ?? NextValue(args, ref i);
                    if (v == null) { parseError = "缺少 --code-size 的参数"; break; }
                    opt.CodeSize = v;
                }
                else if (lower == "--code-loc")
                {
                    string v = inlineValue ?? NextValue(args, ref i);
                    if (v == null) { parseError = "缺少 --code-loc 的参数"; break; }
                    opt.CodeLoc = v;
                }
                else if (lower == "--iram-size")
                {
                    string v = inlineValue ?? NextValue(args, ref i);
                    if (v == null) { parseError = "缺少 --iram-size 的参数"; break; }
                    opt.IramSize = v;
                }
                else if (lower == "--xram-size")
                {
                    string v = inlineValue ?? NextValue(args, ref i);
                    if (v == null) { parseError = "缺少 --xram-size 的参数"; break; }
                    opt.XramSize = v;
                }
                else if (lower == "--opt")
                {
                    string v = inlineValue ?? NextValue(args, ref i);
                    if (v == null) { parseError = "缺少 --opt 的参数"; break; }
                    opt.Optimize = v;
                }
                else if (lower == "--std")
                {
                    string v = inlineValue ?? NextValue(args, ref i);
                    if (v == null) { parseError = "缺少 --std 的参数"; break; }
                    opt.Standard = v;
                }
                else if (lower == "--bin")
                {
                    opt.GenerateBin = true;
                }
                else if (lower == "--stack-auto")
                {
                    opt.StackAuto = true;
                }
                else if (lower == "--no-keil-compat")
                {
                    opt.KeilCompat = false;
                }
                else if (lower == "-i" || lower == "--include-dir")
                {
                    string v = inlineValue ?? NextValue(args, ref i);
                    if (v == null) { parseError = "缺少 -I 的参数"; break; }
                    opt.IncludeDirs.Add(v);
                }
                else if (lower == "--sdcc")
                {
                    string v = inlineValue ?? NextValue(args, ref i);
                    if (v == null) { parseError = "缺少 --sdcc 的参数"; break; }
                    opt.SdccPath = v;
                }
                else if (lower == "--extra")
                {
                    string v = inlineValue ?? NextValue(args, ref i);
                    if (v == null) { parseError = "缺少 --extra 的参数"; break; }
                    opt.ExtraArgs = v;
                }
                else if (lower == "--version")
                {
                    Console.WriteLine("c2hex 1.0 (Keil C51 -> SDCC -> Intel HEX)");
                    return 0;
                }
                else if (a.StartsWith("-"))
                {
                    parseError = "未知选项: " + a;
                    break;
                }
                else
                {
                    sources.Add(a);
                }
            }

            if (showHelp)
            {
                PrintUsage();
                return 0;
            }
            if (parseError != null)
            {
                Console.WriteLine("错误: " + parseError);
                Console.WriteLine();
                PrintUsage();
                return 2;
            }
            if (sources.Count == 0)
            {
                Console.WriteLine("错误: 请至少指定一个 .c 源文件。");
                Console.WriteLine();
                PrintUsage();
                return 2;
            }

            opt.SourceFiles = sources;
            if (string.IsNullOrEmpty(opt.OutputPath))
            {
                opt.OutputPath = Path.ChangeExtension(Path.GetFullPath(sources[0]), ".hex");
            }

            Builder builder = new Builder();
            BuildResult r = builder.Build(opt);

            if (r.Log.Length > 0) Console.WriteLine(r.Log);
            if (r.Status == BuildStatus.Success)
            {
                Console.WriteLine("成功: " + r.HexPath);
                if (!string.IsNullOrEmpty(r.BinPath)) Console.WriteLine("BIN: " + r.BinPath);
                return 0;
            }
            if (r.Status == BuildStatus.CompileError) { Console.WriteLine("失败: " + r.Message); return 1; }
            Console.WriteLine("错误: " + r.Message);
            return r.Status == BuildStatus.InvalidInput ? 2 : 3;
        }

        private static string NextValue(string[] args, ref int i)
        {
            if (i + 1 >= args.Length) return null;
            i++;
            return args[i];
        }

        private static void PrintUsage()
        {
            Console.WriteLine("c2hex - 把 8051 C 源码编译为 Intel HEX");
            Console.WriteLine();
            Console.WriteLine("用法:");
            Console.WriteLine("  c2hex main.c -o out.hex [选项]");
            Console.WriteLine("  c2hex main.c driver.c -o out.hex [选项]");
            Console.WriteLine();
            Console.WriteLine("常用选项:");
            Console.WriteLine("  -o, --output <file.hex>    输出 HEX 文件（默认与第一个源文件同名 .hex）");
            Console.WriteLine("  -d, --device <header.h>    器件头文件，如 8051.h / 8052.h / stc89.h / stc12.h（默认 8051.h）");
            Console.WriteLine("  -m, --model <small|medium|large|huge>  存储模式（默认 small）");
            Console.WriteLine("      --code-size <n>        Flash 大小，如 4096 或 0x1000（默认 65536）");
            Console.WriteLine("      --code-loc <n>         代码起始地址（默认 0）");
            Console.WriteLine("      --iram-size <n>        内部 RAM 大小（默认 256）");
            Console.WriteLine("      --xram-size <n>        外部 RAM 大小（默认 65536）");
            Console.WriteLine("      --opt <size|speed>     优化方向（默认 size）");
            Console.WriteLine("      --stack-auto           自动变量放入栈（可重入）");
            Console.WriteLine("      --std <c99|c11|...>    语言标准");
            Console.WriteLine("      --bin                  同时生成 .bin");
            Console.WriteLine("  -I, --include-dir <dir>    附加头文件目录（可多次）");
            Console.WriteLine("      --no-keil-compat       关闭 Keil C51 语法兼容");
            Console.WriteLine("      --sdcc <path>          指定 sdcc.exe 或 SDCC bin 目录");
            Console.WriteLine("      --extra \"<args>\"       追加给链接步骤的 SDCC 参数");
            Console.WriteLine("  -h, --help                 显示帮助");
            Console.WriteLine("      --version              显示版本");
            Console.WriteLine();
            Console.WriteLine("说明:");
            Console.WriteLine("  工具内置 SDCC 4.6.0（8051 交叉编译器）。会自动把常见的 Keil C51 写法");
            Console.WriteLine("  （sfr/sbit/bit/data/xdata/code/interrupt/using/_at_ 等）转换为 SDCC 语法。");
            Console.WriteLine("  退出码: 0 成功；1 编译/链接失败；2 参数或输入错误；3 工具链环境错误。");
        }
    }
}
