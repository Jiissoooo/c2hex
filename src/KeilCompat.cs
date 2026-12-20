using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace C2Hex
{
    public class C2HexException : Exception
    {
        public C2HexException(string message) : base(message) { }
    }

    public enum TokenKind
    {
        Identifier,
        Number,
        String,
        Char,
        Comment,
        Whitespace,
        Directive,
        Punct
    }

    public class Token
    {
        public TokenKind Kind;
        public string Text;
        public int Line;

        public Token(TokenKind kind, string text, int line)
        {
            Kind = kind;
            Text = text;
            Line = line;
        }
    }

    public class IncludeRef
    {
        public string Name;
        public bool IsAngle;
        public int Line;
    }

    /// <summary>解析 SDCC 器件头文件，收集 SFR 名称到地址的映射（用于换算 Keil 的 sbit）。</summary>
    public class SfrTable
    {
        private readonly Dictionary<string, int> map = new Dictionary<string, int>(StringComparer.Ordinal);

        public void Set(string name, int address)
        {
            map[name] = address;
        }

        public bool TryGet(string name, out int address)
        {
            return map.TryGetValue(name, out address);
        }

        public void LoadFromHeaderText(string text)
        {
            if (text == null) return;

            // SDCC 头文件: __sfr __at (0x90) P1;
            foreach (Match m in Regex.Matches(text, @"__sfr\s+__at\s*\(\s*(0x[0-9A-Fa-f]+|\d+)\s*\)\s*([A-Za-z_][A-Za-z0-9_]*)"))
            {
                int addr;
                if (KeilCompat.ParseIntLiteral(m.Groups[1].Value, out addr)) Set(m.Groups[2].Value, addr);
            }
            // SDCC 头文件: SFR(P4, 0xE8);
            foreach (Match m in Regex.Matches(text, @"\bSFR\s*\(\s*([A-Za-z_][A-Za-z0-9_]*)\s*,\s*(0x[0-9A-Fa-f]+|\d+)\s*\)"))
            {
                int addr;
                if (KeilCompat.ParseIntLiteral(m.Groups[2].Value, out addr)) Set(m.Groups[1].Value, addr);
            }
            // Keil 官方头文件风格: sfr P1 = 0x90;
            foreach (Match m in Regex.Matches(text, @"\bsfr\s+([A-Za-z_][A-Za-z0-9_]*)\s*=\s*(0x[0-9A-Fa-f]+|\d+)\s*;"))
            {
                int addr;
                if (KeilCompat.ParseIntLiteral(m.Groups[2].Value, out addr)) Set(m.Groups[1].Value, addr);
            }
        }
    }

    public class TransformContext
    {
        public SfrTable Sfr = new SfrTable();
        public string FilePath = "";
        /// <summary>尖括号 include 的兼容映射：输入小写文件名，返回替换后的文件名；返回 null 表示不改写。</summary>
        public Func<string, string> MapAngleInclude;
        public bool KeilCompat = true;
    }

    /// <summary>
    /// 把常见的 Keil C51 语法（sfr/sbit/bit/data/xdata/code/interrupt/using/_at_ 等）
    /// 转换成 SDCC 能接受的写法。注释与字符串内容保持不变。
    /// </summary>
    public static class KeilCompat
    {
        private static readonly Dictionary<string, string> QualifierMap = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "data", "__data" },
            { "idata", "__idata" },
            { "xdata", "__xdata" },
            { "pdata", "__pdata" },
            { "code", "__code" },
            { "bdata", "__data" },
            { "bit", "__bit" }
        };

        private static readonly HashSet<string> KeilPragmas = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "SMALL", "COMPACT", "LARGE", "OPTIMIZE", "NOAREGS", "AREGS", "REGPARMS",
            "NOINTPROMOTE", "INTPROMOTE", "DISABLE", "RECURSION", "NOVECTR", "ROM",
            "NOEXTEND", "NOINTVECTOR", "SAVE", "RESTORE", "DATA"
        };

        private static readonly HashSet<string> TypeKeywords = new HashSet<string>(StringComparer.Ordinal)
        {
            "auto", "char", "const", "double", "enum", "extern", "float", "int", "long",
            "register", "short", "signed", "static", "struct", "typedef", "union",
            "unsigned", "void", "volatile", "_Bool"
        };

        public static bool ParseIntLiteral(string s, out int value)
        {
            value = 0;
            if (s == null) return false;
            string t = s.Trim();
            while (t.Length > 0 && "uUlL".IndexOf(t[t.Length - 1]) >= 0) t = t.Substring(0, t.Length - 1);
            if (t.Length == 0) return false;
            if (t.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
                return int.TryParse(t.Substring(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out value);
            return int.TryParse(t, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
        }

        private static bool IsIdentStart(char c)
        {
            return (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || c == '_';
        }

        private static bool IsIdentPart(char c)
        {
            return IsIdentStart(c) || (c >= '0' && c <= '9');
        }

        private static bool IsDigit(char c)
        {
            return c >= '0' && c <= '9';
        }

        public static List<Token> Tokenize(string s)
        {
            List<Token> list = new List<Token>();
            if (s == null) return list;
            int n = s.Length;
            int i = 0;
            int line = 1;
            bool atLineStart = true;

            while (i < n)
            {
                char c = s[i];

                if (c == '\r')
                {
                    int st = i;
                    if (i + 1 < n && s[i + 1] == '\n') i += 2; else i++;
                    list.Add(new Token(TokenKind.Whitespace, s.Substring(st, i - st), line));
                    line++;
                    atLineStart = true;
                    continue;
                }
                if (c == '\n')
                {
                    list.Add(new Token(TokenKind.Whitespace, "\n", line));
                    i++;
                    line++;
                    atLineStart = true;
                    continue;
                }
                if (c == ' ' || c == '\t' || c == '\f' || c == '\v')
                {
                    int st = i;
                    while (i < n && (s[i] == ' ' || s[i] == '\t' || s[i] == '\f' || s[i] == '\v')) i++;
                    list.Add(new Token(TokenKind.Whitespace, s.Substring(st, i - st), line));
                    continue;
                }

                if (atLineStart && c == '#')
                {
                    int st = i;
                    int stLine = line;
                    while (i < n)
                    {
                        char ch = s[i];
                        if (ch == '\\')
                        {
                            if (i + 1 < n && s[i + 1] == '\n') { i += 2; line++; continue; }
                            if (i + 1 < n && s[i + 1] == '\r')
                            {
                                i += 2;
                                if (i < n && s[i] == '\n') i++;
                                line++;
                                continue;
                            }
                            i++;
                            continue;
                        }
                        if (ch == '\r')
                        {
                            if (i + 1 < n && s[i + 1] == '\n') i += 2; else i++;
                            line++;
                            break;
                        }
                        if (ch == '\n') { i++; line++; break; }
                        i++;
                    }
                    list.Add(new Token(TokenKind.Directive, s.Substring(st, i - st), stLine));
                    atLineStart = true;
                    continue;
                }

                if (c == '/' && i + 1 < n && s[i + 1] == '/')
                {
                    int st = i;
                    while (i < n && s[i] != '\n' && s[i] != '\r') i++;
                    list.Add(new Token(TokenKind.Comment, s.Substring(st, i - st), line));
                    atLineStart = false;
                    continue;
                }

                if (c == '/' && i + 1 < n && s[i + 1] == '*')
                {
                    int st = i;
                    int stLine = line;
                    i += 2;
                    while (i < n)
                    {
                        if (s[i] == '*' && i + 1 < n && s[i + 1] == '/')
                        {
                            i += 2;
                            break;
                        }
                        if (s[i] == '\n') line++;
                        i++;
                    }
                    list.Add(new Token(TokenKind.Comment, s.Substring(st, i - st), stLine));
                    continue;
                }

                if (c == '"' || c == '\'')
                {
                    char q = c;
                    int st = i;
                    int stLine = line;
                    i++;
                    while (i < n)
                    {
                        char ch = s[i];
                        if (ch == '\\' && i + 1 < n)
                        {
                            if (s[i + 1] == '\n') line++;
                            i += 2;
                            continue;
                        }
                        if (ch == q) { i++; break; }
                        if (ch == '\n') line++;
                        i++;
                    }
                    list.Add(new Token(q == '"' ? TokenKind.String : TokenKind.Char, s.Substring(st, i - st), stLine));
                    atLineStart = false;
                    continue;
                }

                if (IsIdentStart(c))
                {
                    int st = i;
                    i++;
                    while (i < n && IsIdentPart(s[i])) i++;
                    list.Add(new Token(TokenKind.Identifier, s.Substring(st, i - st), line));
                    atLineStart = false;
                    continue;
                }

                if (IsDigit(c))
                {
                    int st = i;
                    i++;
                    while (i < n && (IsIdentPart(s[i]) || s[i] == '.')) i++;
                    list.Add(new Token(TokenKind.Number, s.Substring(st, i - st), line));
                    atLineStart = false;
                    continue;
                }

                list.Add(new Token(TokenKind.Punct, c.ToString(), line));
                i++;
                atLineStart = false;
            }

            return list;
        }

        private static bool IsTrivia(Token t)
        {
            return t.Kind == TokenKind.Whitespace || t.Kind == TokenKind.Comment;
        }

        private static int NextSig(List<Token> toks, int i)
        {
            for (int j = i + 1; j < toks.Count; j++)
            {
                if (!IsTrivia(toks[j])) return j;
            }
            return -1;
        }

        private static int PrevSig(List<Token> toks, int i)
        {
            for (int j = i - 1; j >= 0; j--)
            {
                if (!IsTrivia(toks[j])) return j;
            }
            return -1;
        }

        private static bool IsPunct(Token t, string p)
        {
            return t.Kind == TokenKind.Punct && t.Text == p;
        }

        private static bool IsIdentifier(Token t, string name)
        {
            return t.Kind == TokenKind.Identifier && t.Text == name;
        }

        private static bool IsMemberAccess(List<Token> toks, int idx)
        {
            int p = PrevSig(toks, idx);
            if (p < 0) return false;
            if (IsPunct(toks[p], ".")) return true;
            if (IsPunct(toks[p], ">"))
            {
                int pp = PrevSig(toks, p);
                if (pp >= 0 && IsPunct(toks[pp], "-")) return true;
            }
            return false;
        }

        private static bool ParseIncludeDirective(string directive, out bool isAngle, out string name, out int openIdx, out int closeIdx)
        {
            isAngle = false;
            name = null;
            openIdx = -1;
            closeIdx = -1;
            Match m = Regex.Match(directive, @"^[ \t]*#[ \t]*include[ \t]*(<([^>\r\n]+)>|""([^""\r\n]+)"")");
            if (!m.Success) return false;
            if (m.Groups[2].Success)
            {
                isAngle = true;
                name = m.Groups[2].Value.Trim();
                openIdx = directive.IndexOf('<', m.Index);
                closeIdx = directive.IndexOf('>', openIdx + 1);
                return openIdx >= 0 && closeIdx > openIdx;
            }
            isAngle = false;
            name = m.Groups[3].Value.Trim();
            return true;
        }

        public static List<IncludeRef> ExtractIncludes(string text)
        {
            List<IncludeRef> result = new List<IncludeRef>();
            List<Token> toks = Tokenize(text);
            foreach (Token t in toks)
            {
                if (t.Kind != TokenKind.Directive) continue;
                bool isAngle;
                string name;
                int openIdx, closeIdx;
                if (ParseIncludeDirective(t.Text, out isAngle, out name, out openIdx, out closeIdx))
                {
                    IncludeRef r = new IncludeRef();
                    r.Name = name;
                    r.IsAngle = isAngle;
                    r.Line = t.Line;
                    result.Add(r);
                }
            }
            return result;
        }

        private static Token MakeId(string text, int line) { return new Token(TokenKind.Identifier, text, line); }
        private static Token MakeNum(string text, int line) { return new Token(TokenKind.Number, text, line); }
        private static Token MakePunct(string text, int line) { return new Token(TokenKind.Punct, text, line); }
        private static Token MakeWs(string text) { return new Token(TokenKind.Whitespace, text, 0); }

        private static string GetLineEnding(string directive)
        {
            if (directive.EndsWith("\r\n")) return "\r\n";
            if (directive.EndsWith("\n")) return "\n";
            return "\n";
        }

        public static string Transform(string text, TransformContext ctx)
        {
            List<Token> toks = Tokenize(text);
            if (!ctx.KeilCompat)
            {
                // 即使关闭 Keil 语法兼容，也做设备头文件 include 的名称修正
                RewriteDirectives(toks, ctx, false);
                return Concat(toks);
            }

            RewriteDirectives(toks, ctx, true);
            CollectLocalSfr(toks, ctx);
            RewritePortBitMacros(toks, ctx);
            toks = ApplyAtAttributes(toks, ctx);
            toks = ApplyMainTransforms(toks, ctx);
            return Concat(toks);
        }

        /// <summary>
        /// 把 Keil 常见的 `#define LED P1^0` 宏定义为 SDCC 的 `#define LED P1_0`。
        /// 注意：仅当宏体恰好是 `SFR名称 ^ 位号` 且 SFR 已知时转换。
        /// </summary>
        private static void RewritePortBitMacros(List<Token> toks, TransformContext ctx)
        {
            for (int i = 0; i < toks.Count; i++)
            {
                Token t = toks[i];
                if (t.Kind != TokenKind.Directive) continue;
                Match m = Regex.Match(t.Text, @"^([ \t]*#[ \t]*define[ \t]+[A-Za-z_][A-Za-z0-9_]*[ \t]+)([A-Za-z_][A-Za-z0-9_]*)[ \t]*\^[ \t]*([0-7])([ \t]*(?://[^\r\n]*)?)(\r?\n)?$");
                if (!m.Success) continue;
                string sfrName = m.Groups[2].Value;
                int addr;
                if (!ctx.Sfr.TryGet(sfrName, out addr)) continue;
                t.Text = m.Groups[1].Value + sfrName + "_" + m.Groups[3].Value + m.Groups[4].Value + (m.Groups[5].Success ? m.Groups[5].Value : "");
            }
        }

        private static bool TryParseSbitDirect(List<Token> toks, int keywordIdx, out string name, out int bitAddr, out int semiIdx)
        {
            name = null;
            bitAddr = 0;
            semiIdx = -1;
            int j = NextSig(toks, keywordIdx);
            if (j < 0 || toks[j].Kind != TokenKind.Identifier) return false;
            name = toks[j].Text;
            int k = NextSig(toks, j);
            if (k < 0 || !IsPunct(toks[k], "=")) return false;
            int v = NextSig(toks, k);
            if (v < 0 || toks[v].Kind != TokenKind.Number) return false;
            int semi = NextSig(toks, v);
            if (semi < 0 || !IsPunct(toks[semi], ";")) return false;
            if (!ParseIntLiteral(toks[v].Text, out bitAddr)) return false;
            semiIdx = semi;
            return true;
        }

        /// <summary>预扫描文件内定义的 sfr name = addr; 以便 sbit 换算时能用到后面的定义。</summary>
        private static void CollectLocalSfr(List<Token> toks, TransformContext ctx)
        {
            for (int i = 0; i < toks.Count; i++)
            {
                Token t = toks[i];
                if (t.Kind != TokenKind.Identifier || t.Text != "sfr") continue;
                if (IsMemberAccess(toks, i)) continue;
                string name;
                List<Token> expr;
                int semiIdx;
                if (TryParseSimpleDecl(toks, i, out name, out expr, out semiIdx))
                {
                    int literal;
                    if (TryEvalExprLiteral(expr, out literal)) ctx.Sfr.Set(name, literal);
                }
            }
        }

        private static string Concat(List<Token> toks)
        {
            StringBuilder sb = new StringBuilder();
            foreach (Token t in toks) sb.Append(t.Text);
            return sb.ToString();
        }

        private static void RewriteDirectives(List<Token> toks, TransformContext ctx, bool removeKeilPragmas)
        {
            for (int i = 0; i < toks.Count; i++)
            {
                Token t = toks[i];
                if (t.Kind != TokenKind.Directive) continue;

                bool isAngle;
                string name;
                int openIdx, closeIdx;
                if (ParseIncludeDirective(t.Text, out isAngle, out name, out openIdx, out closeIdx))
                {
                    if (isAngle && ctx.MapAngleInclude != null)
                    {
                        string mapped = ctx.MapAngleInclude(name.ToLowerInvariant());
                        if (mapped != null && mapped.Length > 0 && mapped != name)
                        {
                            t.Text = t.Text.Substring(0, openIdx + 1) + mapped + t.Text.Substring(closeIdx);
                        }
                    }
                    continue;
                }

                if (removeKeilPragmas)
                {
                    Match m = Regex.Match(t.Text, @"^[ \t]*#[ \t]*pragma[ \t]+([A-Za-z0-9_]+)");
                    if (m.Success)
                    {
                        string pname = m.Groups[1].Value;
                        if (string.Equals(pname, "ASM", StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(pname, "ENDASM", StringComparison.OrdinalIgnoreCase))
                        {
                            throw new C2HexException(ctx.FilePath + ": 第 " + t.Line +
                                " 行：不支持 Keil 的 #pragma ASM 内联汇编块，请改用标准 C 或 SDCC 的 __asm/__endasm 内联汇编。");
                        }
                        if (KeilPragmas.Contains(pname))
                        {
                            string firstLine = t.Text.Replace("\r\n", "\n").Split('\n')[0].Trim();
                            // 保持行号不变：注释 + 原有的换行数
                            int newlineCount = 0;
                            foreach (char ch in t.Text) if (ch == '\n') newlineCount++;
                            StringBuilder rep = new StringBuilder();
                            rep.Append("// [c2hex] 已忽略 Keil pragma: ").Append(firstLine);
                            for (int k = 0; k < newlineCount; k++) rep.Append("\n");
                            t.Text = rep.ToString();
                        }
                    }
                }
            }
        }

        private class AtAction
        {
            public int InsertBefore;
            public int RemoveStart;
            public int RemoveEnd;
            public List<Token> Insert;
        }

        private static List<Token> ApplyAtAttributes(List<Token> toks, TransformContext ctx)
        {
            List<AtAction> actions = new List<AtAction>();
            for (int i = 0; i < toks.Count; i++)
            {
                Token t = toks[i];
                if (!IsIdentifier(t, "_at_")) continue;
                if (t.Kind == TokenKind.Directive) continue;
                if (IsMemberAccess(toks, i)) continue;

                int pPrev = PrevSig(toks, i);
                int nameIdx = -1;
                if (pPrev >= 0 && IsPunct(toks[pPrev], "]"))
                {
                    int depth = 0;
                    int j = pPrev;
                    for (; j >= 0; j--)
                    {
                        if (IsPunct(toks[j], "]")) depth++;
                        else if (IsPunct(toks[j], "["))
                        {
                            depth--;
                            if (depth == 0) break;
                        }
                    }
                    if (j > 0)
                    {
                        int before = PrevSig(toks, j - 1);
                        if (before >= 0 && toks[before].Kind == TokenKind.Identifier && !TypeKeywords.Contains(toks[before].Text))
                            nameIdx = before;
                    }
                }
                else if (pPrev >= 0 && toks[pPrev].Kind == TokenKind.Identifier && !TypeKeywords.Contains(toks[pPrev].Text))
                {
                    nameIdx = pPrev;
                }
                if (nameIdx < 0) continue;

                int depthParen = 0, depthBracket = 0;
                int endIdx = -1;
                for (int j = i + 1; j < toks.Count; j++)
                {
                    Token tk = toks[j];
                    if (tk.Kind == TokenKind.Punct)
                    {
                        char ch = tk.Text[0];
                        if (ch == '(') depthParen++;
                        else if (ch == ')') { if (depthParen > 0) depthParen--; }
                        else if (ch == '[') depthBracket++;
                        else if (ch == ']') { if (depthBracket > 0) depthBracket--; }
                        else if (depthParen == 0 && depthBracket == 0 && (ch == ';' || ch == '='))
                        {
                            endIdx = j;
                            break;
                        }
                    }
                    else if (tk.Kind == TokenKind.Directive)
                    {
                        break;
                    }
                }
                if (endIdx < 0) continue;

                int es = i + 1, ee = endIdx - 1;
                while (es <= ee && IsTrivia(toks[es])) es++;
                while (ee >= es && IsTrivia(toks[ee])) ee--;
                if (es > ee) continue;

                List<Token> insert = new List<Token>();
                insert.Add(MakeId("__at", t.Line));
                insert.Add(MakeWs(" "));
                insert.Add(MakePunct("(", t.Line));
                for (int k = es; k <= ee; k++) insert.Add(toks[k]);
                insert.Add(MakePunct(")", t.Line));
                insert.Add(MakeWs(" "));

                AtAction a = new AtAction();
                a.InsertBefore = nameIdx;
                a.RemoveStart = i;
                a.RemoveEnd = endIdx;
                a.Insert = insert;
                actions.Add(a);
                i = endIdx - 1;
            }

            if (actions.Count == 0) return toks;

            List<Token> result = new List<Token>();
            for (int k = 0; k < toks.Count; k++)
            {
                bool skip = false;
                for (int a = 0; a < actions.Count; a++)
                {
                    AtAction act = actions[a];
                    if (act.InsertBefore == k)
                    {
                        result.AddRange(act.Insert);
                    }
                    if (k >= act.RemoveStart && k < act.RemoveEnd)
                    {
                        skip = true;
                    }
                }
                if (!skip) result.Add(toks[k]);
            }
            return result;
        }

        private static bool IsQualifierPosition(List<Token> toks, int idx)
        {
            int nx = NextSig(toks, idx);
            if (nx < 0) return false;
            Token t = toks[nx];
            if (t.Kind == TokenKind.Identifier) return true;
            if (IsPunct(t, "*")) return true;
            return false;
        }

        private static List<Token> ApplyMainTransforms(List<Token> toks, TransformContext ctx)
        {
            List<Token> outList = new List<Token>();
            int i = 0;
            while (i < toks.Count)
            {
                Token t = toks[i];
                if (t.Kind == TokenKind.Identifier && !IsMemberAccess(toks, i))
                {
                    string s = t.Text;

                    if (s == "sfr" || s == "sfr16")
                    {
                        string name;
                        List<Token> expr;
                        int semiIdx;
                        if (TryParseSimpleDecl(toks, i, out name, out expr, out semiIdx))
                        {
                            EmitSfr(outList, s, name, expr, t.Line, ctx);
                            i = semiIdx + 1;
                            continue;
                        }
                    }
                    else if (s == "sbit")
                    {
                        string name;
                        int bitAddr;
                        int semiIdx;
                        if (TryParseSbit(toks, i, ctx, out name, out bitAddr, out semiIdx) ||
                            TryParseSbitDirect(toks, i, out name, out bitAddr, out semiIdx))
                        {
                            outList.Add(MakeId("__sbit", t.Line));
                            outList.Add(MakeWs(" "));
                            outList.Add(MakeId("__at", t.Line));
                            outList.Add(MakeWs(" "));
                            outList.Add(MakePunct("(", t.Line));
                            outList.Add(MakeNum("0x" + bitAddr.ToString("X2"), t.Line));
                            outList.Add(MakePunct(")", t.Line));
                            outList.Add(MakeWs(" "));
                            outList.Add(MakeId(name, t.Line));
                            outList.Add(MakePunct(";", t.Line));
                            i = semiIdx + 1;
                            continue;
                        }
                    }
                    else if ((s == "interrupt" || s == "using"))
                    {
                        int nx = NextSig(toks, i);
                        if (nx >= 0 && toks[nx].Kind == TokenKind.Number && IsIntegerToken(toks[nx].Text))
                        {
                            outList.Add(MakeId("__" + s, t.Line));
                            outList.Add(MakePunct("(", t.Line));
                            outList.Add(toks[nx]);
                            outList.Add(MakePunct(")", t.Line));
                            i = nx + 1;
                            continue;
                        }
                    }
                    else if (s == "reentrant")
                    {
                        outList.Add(MakeId("__reentrant", t.Line));
                        i++;
                        continue;
                    }
                    else if (QualifierMap.ContainsKey(s) && IsQualifierPosition(toks, i))
                    {
                        outList.Add(MakeId(QualifierMap[s], t.Line));
                        i++;
                        continue;
                    }
                }
                outList.Add(t);
                i++;
            }
            return outList;
        }

        private static bool IsIntegerToken(string text)
        {
            int v;
            return ParseIntLiteral(text, out v);
        }

        private static bool TryParseSimpleDecl(List<Token> toks, int keywordIdx, out string name, out List<Token> expr, out int semiIdx)
        {
            name = null;
            expr = new List<Token>();
            semiIdx = -1;

            int j = NextSig(toks, keywordIdx);
            if (j < 0 || toks[j].Kind != TokenKind.Identifier) return false;
            name = toks[j].Text;

            int k = NextSig(toks, j);
            if (k < 0 || !IsPunct(toks[k], "=")) return false;

            int depth = 0;
            int m = -1;
            for (int p = k + 1; p < toks.Count; p++)
            {
                Token tk = toks[p];
                if (tk.Kind == TokenKind.Punct)
                {
                    char ch = tk.Text[0];
                    if (ch == '(' || ch == '[') depth++;
                    else if (ch == ')' || ch == ']') { if (depth > 0) depth--; }
                    else if (depth == 0 && ch == ';') { m = p; break; }
                }
                else if (tk.Kind == TokenKind.Directive)
                {
                    return false;
                }
            }
            if (m < 0) return false;

            int es = k + 1, ee = m - 1;
            while (es <= ee && IsTrivia(toks[es])) es++;
            while (ee >= es && IsTrivia(toks[ee])) ee--;
            if (es > ee) return false;
            for (int p = es; p <= ee; p++) expr.Add(toks[p]);
            semiIdx = m;
            return true;
        }

        private static bool TryParseSbit(List<Token> toks, int keywordIdx, TransformContext ctx, out string name, out int bitAddr, out int semiIdx)
        {
            name = null;
            bitAddr = 0;
            semiIdx = -1;

            int j = NextSig(toks, keywordIdx);
            if (j < 0 || toks[j].Kind != TokenKind.Identifier) return false;
            name = toks[j].Text;

            int k = NextSig(toks, j);
            if (k < 0 || !IsPunct(toks[k], "=")) return false;

            int baseIdx = NextSig(toks, k);
            if (baseIdx < 0) return false;

            int caret = NextSig(toks, baseIdx);
            if (caret < 0 || !IsPunct(toks[caret], "^")) return false;

            int bitTokIdx = NextSig(toks, caret);
            if (bitTokIdx < 0 || toks[bitTokIdx].Kind != TokenKind.Number) return false;

            int semi = NextSig(toks, bitTokIdx);
            if (semi < 0 || !IsPunct(toks[semi], ";")) return false;

            int bit;
            if (!ParseIntLiteral(toks[bitTokIdx].Text, out bit))
            {
                throw new C2HexException(ctx.FilePath + ": 第 " + toks[bitTokIdx].Line +
                    " 行：sbit '" + name + "' 的位号不是整数常量。");
            }

            int baseAddr = 0;
            bool found = false;
            Token baseTok = toks[baseIdx];
            if (baseTok.Kind == TokenKind.Number)
            {
                found = ParseIntLiteral(baseTok.Text, out baseAddr);
            }
            else if (baseTok.Kind == TokenKind.Identifier)
            {
                found = ctx.Sfr.TryGet(baseTok.Text, out baseAddr);
            }

            if (!found)
            {
                throw new C2HexException(ctx.FilePath + ": 第 " + toks[keywordIdx].Line +
                    " 行：无法确定 sbit '" + name + "' 的位地址，基址 '" + baseTok.Text +
                    "' 不是已知 SFR。请选择正确的器件头文件；若基址是 bdata 变量，请改用普通位变量 (bit) 或直接操作字节。");
            }
            if (bit < 0 || bit > 7)
            {
                throw new C2HexException(ctx.FilePath + ": 第 " + toks[bitTokIdx].Line +
                    " 行：sbit '" + name + "' 的位号 " + bit + " 超出 0..7。");
            }

            bitAddr = baseAddr + bit;
            semiIdx = semi;
            return true;
        }

        private static void EmitSfr(List<Token> outList, string keyword, string name, List<Token> expr, int line, TransformContext ctx)
        {
            int literal;
            bool isLiteral = TryEvalExprLiteral(expr, out literal);

            if (keyword == "sfr")
            {
                if (isLiteral) ctx.Sfr.Set(name, literal);
                outList.Add(MakeId("__sfr", line));
                outList.Add(MakeWs(" "));
                outList.Add(MakeId("__at", line));
                outList.Add(MakeWs(" "));
                outList.Add(MakePunct("(", line));
                AddRange(outList, expr);
                outList.Add(MakePunct(")", line));
                outList.Add(MakeWs(" "));
                outList.Add(MakeId(name, line));
                outList.Add(MakePunct(";", line));
            }
            else
            {
                outList.Add(MakeId("__sfr16", line));
                outList.Add(MakeWs(" "));
                outList.Add(MakeId("__at", line));
                outList.Add(MakeWs(" "));
                outList.Add(MakePunct("(", line));
                if (isLiteral)
                {
                    int combined = (((literal + 1) & 0xFF) << 8) | (literal & 0xFF);
                    outList.Add(MakeNum("0x" + combined.ToString("X4"), line));
                }
                else
                {
                    outList.Add(MakePunct("(", line));
                    outList.Add(MakePunct("(", line));
                    outList.Add(MakePunct("(", line));
                    outList.Add(MakePunct("(", line));
                    AddRange(outList, expr);
                    outList.Add(MakePunct(")", line));
                    outList.Add(MakeWs(" "));
                    outList.Add(MakePunct("+", line));
                    outList.Add(MakeWs(" "));
                    outList.Add(MakeNum("1UL", line));
                    outList.Add(MakePunct(")", line));
                    outList.Add(MakeWs(" "));
                    outList.Add(MakePunct("<", line));
                    outList.Add(MakePunct("<", line));
                    outList.Add(MakeWs(" "));
                    outList.Add(MakeNum("8", line));
                    outList.Add(MakePunct(")", line));
                    outList.Add(MakeWs(" "));
                    outList.Add(MakePunct("|", line));
                    outList.Add(MakeWs(" "));
                    outList.Add(MakePunct("(", line));
                    AddRange(outList, expr);
                    outList.Add(MakePunct(")", line));
                    outList.Add(MakePunct(")", line));
                }
                outList.Add(MakePunct(")", line));
                outList.Add(MakeWs(" "));
                outList.Add(MakeId(name, line));
                outList.Add(MakePunct(";", line));
            }
        }

        private static void AddRange(List<Token> dst, List<Token> src)
        {
            for (int i = 0; i < src.Count; i++) dst.Add(src[i]);
        }

        private static bool TryEvalExprLiteral(List<Token> expr, out int value)
        {
            value = 0;
            List<Token> ts = new List<Token>();
            foreach (Token t in expr) if (!IsTrivia(t)) ts.Add(t);
            while (ts.Count >= 3 && IsPunct(ts[0], "(") && IsPunct(ts[ts.Count - 1], ")"))
            {
                int depth = 0;
                bool wrapsAll = true;
                for (int i = 0; i < ts.Count; i++)
                {
                    if (IsPunct(ts[i], "(")) depth++;
                    else if (IsPunct(ts[i], ")"))
                    {
                        depth--;
                        if (depth == 0 && i < ts.Count - 1) { wrapsAll = false; break; }
                    }
                    if (depth < 0) { wrapsAll = false; break; }
                }
                if (!wrapsAll) break;
                ts.RemoveAt(ts.Count - 1);
                ts.RemoveAt(0);
            }
            if (ts.Count != 1 || ts[0].Kind != TokenKind.Number) return false;
            return ParseIntLiteral(ts[0].Text, out value);
        }
    }
}
