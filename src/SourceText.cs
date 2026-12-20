using System;
using System.IO;
using System.Text;

namespace C2Hex
{
    /// <summary>读取源文件文本并保留原编码（GBK / UTF-8 等）。</summary>
    public static class SourceText
    {
        public static string ReadAllText(string path, out Encoding encoding)
        {
            byte[] b = File.ReadAllBytes(path);

            // UTF-8 BOM
            if (b.Length >= 3 && b[0] == 0xEF && b[1] == 0xBB && b[2] == 0xBF)
            {
                encoding = new UTF8Encoding(false);
                return encoding.GetString(b, 3, b.Length - 3);
            }
            // UTF-16 BOM（转为 UTF-8 保存，避免 SDCC 不识别 UTF-16 源码）
            if (b.Length >= 2 && b[0] == 0xFF && b[1] == 0xFE)
            {
                encoding = new UTF8Encoding(false);
                return Encoding.Unicode.GetString(b, 2, b.Length - 2);
            }
            if (b.Length >= 2 && b[0] == 0xFE && b[1] == 0xFF)
            {
                encoding = new UTF8Encoding(false);
                return Encoding.BigEndianUnicode.GetString(b, 2, b.Length - 2);
            }

            // 先按严格 UTF-8 解码；失败则认为是 GBK（Keil 常用编码）
            try
            {
                UTF8Encoding strict = new UTF8Encoding(false, true);
                string s = strict.GetString(b);
                encoding = new UTF8Encoding(false);
                return s;
            }
            catch (DecoderFallbackException)
            {
                encoding = Encoding.GetEncoding(936);
                return encoding.GetString(b);
            }
        }
    }
}
