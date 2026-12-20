using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Arm2Hex
{
    public class IntelHexInfo
    {
        public int TotalRecords;
        public int DataRecords;
        public long DataByteCount;
        public long MinAddress = -1;
        public long MaxAddress = -1;
        public bool HasEof;
        public List<string> Errors = new List<string>();

        public bool Ok
        {
            get { return Errors.Count == 0 && HasEof && DataRecords > 0; }
        }

        public string Summary()
        {
            if (MinAddress < 0 || MaxAddress < 0)
                return "数据 " + DataByteCount + " 字节";
            return "数据 " + DataByteCount + " 字节，地址 0x" + MinAddress.ToString("X8") +
                   " - 0x" + MaxAddress.ToString("X8") + "，数据记录 " + DataRecords + " 条";
        }
    }

    /// <summary>Intel HEX 解析与校验（独立于编译器，用来验证生成的 .hex 是否合法）。</summary>
    public static class IntelHex
    {
        public static IntelHexInfo Parse(string text)
        {
            IntelHexInfo info = new IntelHexInfo();
            if (text == null) text = "";

            string[] rawLines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            long baseAddr = 0;
            for (int ln = 0; ln < rawLines.Length; ln++)
            {
                string line = rawLines[ln].Trim();
                if (line.Length == 0) continue;

                if (line[0] != ':')
                {
                    info.Errors.Add("第 " + (ln + 1) + " 行不是以 ':' 开头");
                    continue;
                }
                if (line.Length < 11)
                {
                    info.Errors.Add("第 " + (ln + 1) + " 行太短");
                    continue;
                }

                int count = -1;
                int addr = 0;
                int type = 0;
                byte[] bytes = null;
                if (!TryParseRecord(line, out count, out addr, out type, out bytes))
                {
                    info.Errors.Add("第 " + (ln + 1) + " 行格式或校验和错误");
                    continue;
                }

                info.TotalRecords++;
                if (type == 0x00)
                {
                    info.DataRecords++;
                    for (int i = 0; i < count; i++)
                    {
                        long a = baseAddr + addr + i;
                        if (info.MinAddress < 0 || a < info.MinAddress) info.MinAddress = a;
                        if (info.MaxAddress < 0 || a > info.MaxAddress) info.MaxAddress = a;
                    }
                    info.DataByteCount += count;
                }
                else if (type == 0x01)
                {
                    info.HasEof = true;
                }
                else if (type == 0x02)
                {
                    if (count < 2) { info.Errors.Add("第 " + (ln + 1) + " 行扩展段地址长度错误"); continue; }
                    baseAddr = ((long)((bytes[4] << 8) | bytes[5])) << 4;
                }
                else if (type == 0x04)
                {
                    if (count < 2) { info.Errors.Add("第 " + (ln + 1) + " 行扩展线性地址长度错误"); continue; }
                    baseAddr = ((long)((bytes[4] << 8) | bytes[5])) << 16;
                }
                else if (type == 0x03 || type == 0x05)
                {
                    // 起始地址记录，忽略
                }
                else
                {
                    info.Errors.Add("第 " + (ln + 1) + " 行未知记录类型 0x" + type.ToString("X2"));
                }
            }

            if (!info.HasEof) info.Errors.Add("缺少文件结束记录 (:00000001FF)");
            if (info.DataRecords == 0) info.Errors.Add("没有数据记录");
            return info;
        }

        private static bool TryParseRecord(string line, out int count, out int addr, out int type, out byte[] bytes)
        {
            count = 0; addr = 0; type = 0; bytes = null;
            if (line.Length % 2 != 1) return false; // ':' + 偶数个十六进制字符

            int payloadLen = (line.Length - 1) / 2;
            if (payloadLen < 5) return false;

            byte[] all = new byte[payloadLen];
            for (int i = 0; i < payloadLen; i++)
            {
                int hi = HexVal(line[1 + i * 2]);
                int lo = HexVal(line[1 + i * 2 + 1]);
                if (hi < 0 || lo < 0) return false;
                all[i] = (byte)((hi << 4) | lo);
            }

            count = all[0];
            if (payloadLen != count + 5) return false;

            addr = (all[1] << 8) | all[2];
            type = all[3];

            int sum = 0;
            for (int i = 0; i < all.Length; i++) sum += all[i];
            if ((sum & 0xFF) != 0) return false;

            bytes = all;
            return true;
        }

        private static int HexVal(char c)
        {
            if (c >= '0' && c <= '9') return c - '0';
            if (c >= 'a' && c <= 'f') return c - 'a' + 10;
            if (c >= 'A' && c <= 'F') return c - 'A' + 10;
            return -1;
        }

        /// <summary>解析规则：以 0x 开头为十六进制，否则十进制。允许 32 位地址。</summary>
        public static bool TryParseNumber(string s, out long value)
        {
            value = 0;
            if (s == null) return false;
            string t = s.Trim().Replace("_", "");
            if (t.Length == 0) return false;
            if (t.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            {
                string h = t.Substring(2);
                if (h.Length == 0) return false;
                ulong u;
                if (!ulong.TryParse(h, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out u)) return false;
                if (u > 0xFFFFFFFFUL) return false;
                value = (long)u;
                return true;
            }
            long v;
            if (!long.TryParse(t, NumberStyles.Integer, CultureInfo.InvariantCulture, out v)) return false;
            if (v < 0 || v > 0xFFFFFFFFL) return false;
            value = v;
            return true;
        }
    }
}
