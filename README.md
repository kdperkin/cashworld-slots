# CashWorld Slots — Galaxy Fortune

Unity 6000.5.1f1 · Universal 3D (URP) · new Input System. Mac path: `/Users/hpg/slots`.

- Open the project, then **CashWorld > Slots > Build Preview Scene** and press Play.
- Sign in with a CashWorld account to play for points (server decides every spin), or press **Play demo**.
- Slots scripts: `Assets/Slots/Scripts` — `GalaxySlotMachine` (cabinet, reels, win show), `SlotsServer` (backend client), `SlotsLogin` (sign-in card), `SlotMath` (demo maths; mirror of the server engine).
- Server side lives in `kdperkin/cashworld-backend` → `cashworld 21/src/slots` (`/api/slots/config`, `/api/slots/spin`), same points wallet and transaction log as Galaxy Raid.
- Character models, effects, fonts and sounds are copies from Galaxy Raid (same GUIDs). `Scripts/Gameplay/FishCreature.cs` is an empty placeholder so the copied prefabs load; no Galaxy Raid game logic is in this project.

Design, pay table and maths: see the CashWorld project doc `SLOTS_GALAXY_FORTUNE.md`.
