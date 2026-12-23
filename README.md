# Last Knight Standing

A 3D first-person medieval melee combat survival game built with **Unity 6 (URP)** and **WebGL**.

Step onto a fortified island castle and battle relentless waves of armored knights across the courtyard and great hall. Earn gold from every kill, upgrade your combat stats at the Blacksmith, and unlock devastating weapons to survive as the **Last Knight Standing**.

---

## Screenshots

| Castle Island Siege | Close-Quarters Katana Combat | Courtyard Archery |
| :---: | :---: | :---: |
| ![Castle Siege](pic/gameplay_castle_siege.png) | ![Katana Combat](pic/gameplay_katana_combat.png) | ![Bow Courtyard](pic/gameplay_bow_courtyard.png) |

---

## Features

- **First-Person Medieval Combat**: Light attacks, charged heavy swings, blocking, shield/weapon bash, kicks, and bow archery.
- **5 Playable Weapons**:
  1. **Sword** *(Starter)*
  2. **Bow** *(Starter)*
  3. **Katana** *(Unlock at 20 kills or via Rewarded Ad)*
  4. **Ironcleaver** — Two-Handed Double Waraxe *(Unlock at 50 kills or via Rewarded Ad)*
  5. **Lionslayer** — Colossal Two-Handed Greatsword *(Unlock at 100 kills or via Rewarded Ad)*
- **Escalating Wave Survival**: Starts with 4 knights in Wave 1 and doubles the enemy force every wave (`4 → 8 → 16 → 32 → 64...`).
- **Blacksmith & Weapon Armory**: Spend earned gold on damage, arrow power, max health, movement speed, and charge speed upgrades.
- **Cinematic Main Menu & Audio**: Real-time 360° orbiting island camera, looping background music, and separate Master / Music / SFX volume & mouse sensitivity settings.
- **WebGL & Y8 Ready**: Responsive WebGL template (`Y8_Responsive`) with Y8 Minimal SDK 2.0 rewarded ads integration.

---

## Controls

| Key | Action |
| :--- | :--- |
| `W` `A` `S` `D` | Move |
| `Shift` | Sprint |
| `Space` | Jump |
| `Mouse` | Look Around |
| `Left Click (LMB)` | Attack / Hold for Heavy Swing / Shoot Bow |
| `Right Click (RMB)` | Block |
| `RMB + LMB` | Bash |
| `F` | Kick |
| `1` – `5` / `Scroll` | Switch Weapons |
| `P` / `ESC` | Pause / Settings / Controls |

---

## Getting Started

1. Clone this repository.
2. Open the project in **Unity 6 (6000.0 LTS)** with **Universal Render Pipeline (URP)**.
3. Press **Play** — the editor automatically starts from `Assets/Scenes/MainMenu.unity`.
4. To build for WebGL, go to **File → Build Profiles → Web** and click **Build** (configured with `PROJECT:Y8_Responsive` template and High Fidelity quality).

---

## Reference

- Base project reference: [BigAndCrispy/Unity-First-Person-Melee](https://github.com/BigAndCrispy/Unity-First-Person-Melee)

---

## License

See [LICENSE](LICENSE) for details.
