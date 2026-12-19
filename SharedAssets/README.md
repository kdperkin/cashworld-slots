# CashWorld shared assets

Master copies of art used across every CashWorld arcade game (Galaxy Fortune slots, Galaxy Raid fish table, and the games to come).

## CashWorld_Cannon_Alphabet — the official CashWorld lettering
50 glyphs: A–Z, 0–9, `$ % & ! ? + − × ÷ = ★ . , :` — metallic silver, gold edge, electric-cyan rim.
- `PNG_1024/` transparent 1024×1024 sprites · `SVG_Vector/` scalable vectors (web, print) · `GLB_3D/` extruded 3D letters (need glTFast in Unity; not tested yet)
- `glyph_manifest.json` character → files, tight bounds and spacing · `Preview.jpg` · `Reference/` original concept

### Using it in a Unity game
Copy these into the game's `Assets/` (paths matter):
1. `Assets/CashWorld/Alphabet/` — packed sprite sheet `CashWorldAlphabet.png` + `CashWorldAlphabet.json` + `Editor/CashWorldAlphabetBuilder.cs`
2. `Assets/Scripts/Gameplay/CashWorldLetters.cs` — turns text into the letters (`CashWorldLetters.Apply(tmpText, "BIG WIN! $1,250")`)

The letter set (`Resources/CashWorldAlphabet`) builds itself on first import, or via **CashWorld > Build Alphabet Letters**.
Galaxy Raid: this replaces its older alphabet and its `AlphabetSpriteBuilder` (same menu item and same `CashWorldLetters` API, so existing calls keep working).
