# Two-Handed Axe Swing Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Keep both hands gripping `Axe_ds(1)_low` (`currentWeapon == 3`) throughout every melee swing with a clean procedural two-handed chop arc and zero camera clipping.

**Architecture:** Track axe swing progress (`axeSwingTimer` / `axeSwingDuration`) in `PlayerController.cs`. Keep `UpdateAxeHoldBlend()` active during `attacking`, apply a procedural two-handed diagonal chop on `upperR` and `wristR` (`UpdateAxeSwingPose()`) while `currentWeapon == 3 && attacking`, and let `UpdateAxeTwoHandPose()` -> `ApplyTwoHandedLeftArmIK()` keep the left hand locked to the lower haft with a downward-outward elbow pole.

**Tech Stack:** Unity 6 (C#, URP), `PlayerController.cs`, Unity MCP CLI Play Mode verification.

**Spec:** `docs/superpowers/specs/2026-12-02-axe-two-hand-swing-design.md`

## Global Constraints
- Only modify `Assets/Scripts/PlayerController.cs` (no changes to weapon 0, 1, 2, or 4).
- Pure-rotation IK only (`UpperArm.L`, `LowerArm.L`, `Wrist.L` `localPosition` remain locked to defaults).
- Must verify in Play Mode (`RenderPipelineManager.endCameraRendering`) at Idle, Charge, Attack mid-swing, and Block.

## Review Focus
- Left arm/bracer entering camera near-plane during `ATTACK1` or `ATTACK2` mid-swing.
- Right-hand `Animator` (`Sword_Slash1` / `Sword_Slash2`) pulling `UpperArm.R` too far left if not counter-rotated or overridden cleanly during `LateUpdate()`.
- `axeGripBlend` / `axeHoldBlend` dropping during `attacking` or failing to release when `IsBlocking` or `isKicking` starts.
- `DealSwordDamage()` timing or `ResetAttack()` leaving `axeSwingActive` stuck `true`.
- Switching weapons mid-swing leaving `axeHoldBlend` or `axeSwingActive` dirty.

---

### Task 1: Add Procedural Two-Handed Axe Swing State & Pose in `PlayerController.cs`

**Files:**
- Modify: `Assets/Scripts/PlayerController.cs:148-155, 505-575, 1875-1940`

**Interfaces:**
- Consumes: `swingDir`, `attacking`, `axeHoldBlend`, `axeGripBlend`, `ApplyTwoHandedLeftArmIK(...)`
- Produces: `UpdateAxeSwingPose()`, `axeSwingTimer`, `axeSwingDuration`

- [ ] **Step 1: Add swing tracking fields and keep `UpdateAxeHoldBlend()` active during `attacking`**
  - In `PlayerController.cs`, add `private float axeSwingTimer;` and `private float axeSwingDuration = 0.55f;` near `axeHoldBlend`.
  - In `UpdateAxeHoldBlend()`, set `bool active = currentWeapon == 3 && !isKicking && !isSwitchingWeapon && !IsBlocking;` (removing `&& !attacking`).
  - In `PerformSwordAttack()` and `ResetAttack()` / `EquipWeapon()`, initialize `axeSwingTimer = 0f;` and `axeSwingDuration = Mathf.Max(0.35f, attackCooldown * 0.72f);` when `currentWeapon == 3`.

- [ ] **Step 2: Implement `UpdateAxeSwingPose()` and call it in `LateUpdate()`**
  - In `LateUpdate()`, after `UpdateAxeRightArmPose()` and before `UpdateAxeTwoHandPose()`, call `UpdateAxeSwingPose()`.
  - When `currentWeapon == 3 && attacking && !isKicking && !IsBlocking`:
    - Advance `axeSwingTimer += Time.deltaTime;` and compute `t = Mathf.Clamp01(axeSwingTimer / Mathf.Max(0.1f, axeSwingDuration))`.
    - Compute a smooth windup -> chop -> follow-through curve:
      - `windup` (`t < 0.28`): pull axe slightly back/up (`-swingDir` side) and raise `upperR` pitch.
      - `chop` (`0.28 <= t <= 0.68`): drive a crisp diagonal two-handed chop across the front (`swingDir < 0` = top-right to bottom-left; `swingDir > 0` = top-left to bottom-right), leaning `wristR` forward so the double-sided axe blade slices forward while keeping `wristR` in front of the chest (`dist(upperL, grip) <= 0.41m`).
      - `recover` (`t > 0.68`): ease smoothly back to the ready two-handed stance.
    - Counter-damping `upperR.localRotation` toward the procedural chop pose so `Sword_Slash1`/`Sword_Slash2` never yanks `Wrist.R` behind the left shoulder.

- [ ] **Step 3: Refresh assets & verify clean compilation**
  - Run: `unity-mcp-cli run-tool rql-mutate --input '{"query":"editor | call RefreshAssets()"}'`
  - Run: `unity-mcp-cli run-tool rql-query --input '{"query":"editor | select isPlaying, isCompiling"}'`
  - Expected: `false|false` with 0 console errors.

- [ ] **Step 4: Play Mode visual & behavioral verification**
  - Enter Play Mode, equip weapon 4 (`EquipWeapon(3)`), trigger `Attack()` (`ATTACK1`), capture `RenderPipelineManager.endCameraRendering` at mid-swing (`~220ms`), verify both hands are on the axe haft and neither arm blocks the camera.
  - Trigger `CanBlockNow(true)` and verify block works cleanly.
  - Exit Play Mode cleanly.
