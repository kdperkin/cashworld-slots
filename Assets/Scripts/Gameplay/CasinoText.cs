using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace FishShooter.Gameplay
{
    /// <summary>
    /// CashWorld casino lettering: bold, easy-to-read fonts with thick outlines, glow and colour gradients.
    /// Every kind of text has its own look so players can tell at a glance what is what:
    ///   Title   - big event / boss banners (Bungee, colour of the event, orange glow)
    ///   Win     - money won (gold, orange glow)
    ///   Warning - warnings (hot red, red glow, blinks)
    ///   Timer   - countdowns (neon green)
    ///   Combo   - combos and multipliers (hot pink / magenta)
    ///   Info    - the help line at the bottom (ice cyan, soft)
    ///   Tag     - values over characters (white on black, tinted by the character)
    ///   Balance - the balance (gold)
    ///   Bet     - the bet (lime green)
    ///   Button  - button labels (white, dark outline)
    /// Fonts and glow materials are built by CashWorld > Build Casino Fonts into Resources/CasinoFonts.
    /// </summary>
    public static class CasinoText
    {
        public enum Style { Title, Win, Warning, Timer, Combo, Info, Tag, Balance, Bet, Button }

        private struct Look { public string font; public Color top, bottom; public bool gradient; }

        private static readonly Dictionary<Style, Look> Looks = new Dictionary<Style, Look>
        {
            { Style.Title,   new Look { font = "Bungee",    top = new Color(1f, 1f, 0.85f),     bottom = new Color(1f, 0.72f, 0.1f),  gradient = true } },
            { Style.Win,     new Look { font = "LilitaOne", top = new Color(1f, 0.97f, 0.62f),  bottom = new Color(1f, 0.66f, 0.0f),  gradient = true } },
            { Style.Warning, new Look { font = "Bungee",    top = new Color(1f, 0.62f, 0.55f),  bottom = new Color(1f, 0.08f, 0.2f),  gradient = true } },
            { Style.Timer,   new Look { font = "Bungee", top = new Color(0.82f, 1f, 0.5f),   bottom = new Color(0.12f, 0.88f, 0.4f), gradient = true } },
            { Style.Combo,   new Look { font = "LilitaOne", top = new Color(1f, 0.75f, 1f),     bottom = new Color(1f, 0.15f, 0.75f), gradient = true } },
            { Style.Info,    new Look { font = "LilitaOne", top = new Color(0.9f, 1f, 1f),      bottom = new Color(0.45f, 0.88f, 1f), gradient = true } },
            { Style.Tag,     new Look { font = "LilitaOne", top = Color.white,                  bottom = Color.white,                 gradient = false } },
            { Style.Balance, new Look { font = "LilitaOne", top = new Color(1f, 0.96f, 0.6f),   bottom = new Color(1f, 0.72f, 0.1f),  gradient = true } },
            { Style.Bet,     new Look { font = "LilitaOne", top = new Color(0.85f, 1f, 0.55f),  bottom = new Color(0.35f, 0.95f, 0.2f), gradient = true } },
            { Style.Button,  new Look { font = "LilitaOne", top = Color.white,                  bottom = new Color(0.92f, 0.95f, 1f), gradient = true } },
        };

        private static readonly Dictionary<string, TMP_FontAsset> Fonts = new Dictionary<string, TMP_FontAsset>();
        private static readonly Dictionary<Style, Material> Mats = new Dictionary<Style, Material>();

        private static TMP_FontAsset Font(string name)
        {
            if (!Fonts.TryGetValue(name, out var f)) { f = Resources.Load<TMP_FontAsset>("CasinoFonts/" + name); Fonts[name] = f; }
            return f;
        }

        private static Material Mat(Style s)
        {
            if (!Mats.TryGetValue(s, out var m)) { m = Resources.Load<Material>("CasinoFonts/Style_" + s); Mats[s] = m; }
            return m;
        }

        /// <summary>Gives a text component the look of a style without changing its words.</summary>
        public static void Dress(TMP_Text t, Style s, Color? tint = null)
        {
            if (t == null) return;
            var look = Looks[s];
            var font = Font(look.font);
            if (font != null) t.font = font;
            var mat = Mat(s);
            if (mat != null) t.fontSharedMaterial = mat;
            t.spriteAsset = null;
            t.fontStyle = FontStyles.Normal;          // the fonts are already heavy; faux-bold would blur them
            t.characterSpacing = s == Style.Title || s == Style.Warning || s == Style.Timer ? 2f : 1f;

            Color top = look.top, bottom = look.bottom;
            if (tint.HasValue && (s == Style.Title || s == Style.Tag))
            {
                // event banners and character tags keep their own colour, brightened at the top
                top = Color.Lerp(tint.Value, Color.white, s == Style.Tag ? 0.65f : 0.55f);
                bottom = s == Style.Tag ? Color.Lerp(tint.Value, Color.white, 0.25f) : tint.Value;
            }
            top.a = bottom.a = 1f;
            t.color = Color.white;
            t.enableVertexGradient = true;
            t.colorGradient = new VertexGradient(top, top, bottom, bottom);
        }

        /// <summary>Sets text in a style. Money like "$12.00" shows as "$12".</summary>
        public static void Apply(TMP_Text t, string text, Style s, Color? tint = null)
        {
            if (t == null) return;
            Dress(t, s, tint);
            t.text = Clean(text);
        }

        public static string Clean(string text) => string.IsNullOrEmpty(text) ? text : text.Replace(".00", "");

        /// <summary>
        /// Pop-ups (boss/level banners, big wins, warnings, free-spin timers) use the official CashWorld Casino
        /// Alphabet letters, spaced out. Characters the alphabet lacks (like ":") use the style's font.
        /// </summary>
        /// <summary>
        /// Writes text in the CashWorld Cannon letters. With no colour the letters keep their painted colours.
        /// Pass a colour (e.g. the Azure Thunder laser) to tint every letter to that colour.
        /// </summary>
        public static void ApplyAlphabet(TMP_Text t, string text, Style s, float spacing = 6f, Color? tint = null)
        {
            if (t == null) return;
            if (CashWorldLetters.Asset == null) { Apply(t, text, s); return; }
            Dress(t, s);
            t.enableVertexGradient = false;
            t.tintAllSprites = tint.HasValue;    // TMP multiplies each letter by the text colour when this is on
            t.color = tint ?? Color.white;
            t.characterSpacing = spacing;
            t.wordSpacing = 20f;
            CashWorldLetters.Apply(t, text);
        }
    }
}
