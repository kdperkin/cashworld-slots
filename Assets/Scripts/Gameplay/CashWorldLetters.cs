using System.Text;
using TMPro;
using UnityEngine;

namespace FishShooter.Gameplay
{
    /// <summary>
    /// The official CashWorld lettering. Turns any text into the CashWorld Casino Alphabet sprites
    /// (A–Z, 0–9, $ % &amp; @ ! ? # + − × ÷ =). Characters the alphabet does not have, like "." or ":", keep the normal font.
    /// Used for banners, warnings, wins and character tags. The balance and the buttons keep the plain font.
    /// Build the sprite set with CashWorld > Build Alphabet Letters.
    /// </summary>
    public static class CashWorldLetters
    {
        private static TMP_SpriteAsset _asset;
        private static bool _loaded;

        public static TMP_SpriteAsset Asset
        {
            get
            {
                if (!_loaded) { _asset = Resources.Load<TMP_SpriteAsset>("CashWorldAlphabet"); _loaded = true; }
                return _asset;
            }
        }

        /// <summary>Sets the text on a TextMeshPro component using the CashWorld letters.</summary>
        public static void Apply(TMP_Text t, string text)
        {
            if (t == null) return;
            if (Asset == null) { t.text = text; return; }
            t.spriteAsset = Asset;
            t.text = Convert(text);
        }

        /// <summary>Rewrites text as sprite tags. "$12.00" shows as "$12" (cents are dropped when they are zero).</summary>
        public static string Convert(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;
            text = text.Replace(".00", "");
            var sb = new StringBuilder(text.Length * 20);
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                // thousands separators between digits are dropped: "1,000" -> "1000"
                if (c == ',' && i > 0 && i + 1 < text.Length && char.IsDigit(text[i - 1]) && char.IsDigit(text[i + 1])) continue;
                string name = NameFor(c);
                if (name != null) sb.Append("<sprite name=\"").Append(name).Append("\">");
                else if (c == '<') sb.Append("<noparse><</noparse>");
                else sb.Append(c);
            }
            return sb.ToString();
        }

        private static string NameFor(char c)
        {
            if (c >= 'a' && c <= 'z') c = (char)(c - 32);
            if ((c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9')) return c.ToString();
            switch (c)
            {
                case '$': return "dollar";
                case '%': return "percent";
                case '&': return "amp";
                case '@': return "at";
                case '!': return "exclaim";
                case '?': return "question";
                case '#': return "hash";
                case '+': return "plus";
                case '-': case '\u2212': return "minus";
                case '\u00D7': return "times";
                case '\u00F7': return "divide";
                case '=': return "equals";
                default: return null;
            }
        }
    }
}
