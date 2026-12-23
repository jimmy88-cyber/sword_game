# Two-Handed Axe Swing Design (Weapon 4: `Axe_ds(1)_low`)

**Date:** 2026-12-02
**Scope:** Small change in `Assets/Scripts/PlayerController.cs`

## Intent & Why
Weapon 4 (`Axe_ds(1)_low`, `currentWeapon == 3`) is a heavy two-handed double-sided battle axe. Currently `UpdateAxeHoldBlend()` sets `active = false` during `attacking`, causing the left hand to let go mid-swing and revert to the one-handed sword slash animation. Both hands must stay on the haft throughout the swing, without the left elbow or upper arm clipping across the camera lens.

## Goals
- Keep both hands gripping the axe haft during Idle, Walk, Charge, and Attack swings (`ATTACK1` / `ATTACK2`).
- Drive a clean procedural two-handed diagonal chop arc (`UpdateAxeSwingPose`) while `currentWeapon == 3 && attacking` so `upperR` and `wristR` swing cleanly in front of the camera instead of pulling behind the left shoulder.
- Keep `UpdateBlockPose` (135° block) and `UpdateSwordChargePose` working cleanly without conflicts.

## Non-Goals
- Do not modify `Sword` (0), `Wooden Bow` (1), `Katana` (2), or `DargonSlayersword` (4).
- Do not add new Animator Controller clips or modify `.anim` files on disk.

## Approaches Considered
1. **Procedural Two-Handed Axe Swing Pose + Left-Hand Pure-Rotation IK (Selected):** Keep `UpdateAxeHoldBlend()` active during `attacking`, neutralize/override the excessive one-handed inward swing on `upperR`/`wristR` via `UpdateAxeSwingPose()`, and keep `ApplyTwoHandedLeftArmIK()` holding `axeGripLocalPos` with a downward-outward `poleDir`.
2. **Constrained 1-Handed `Sword_Slash1/2` Animation + IK:** Rejected because `Sword_Slash1` pulls `Wrist.R` behind the left shoulder at mid-swing, forcing `LowerArm.L` into the camera near-plane.

## Constraints
- No bone `localPosition` stretching on `UpperArm.L`, `LowerArm.L`, or `Wrist.L`.
- Must compile cleanly and be verified in Unity Play Mode across Idle, Charge, Attack (`ATTACK1` & `ATTACK2`), and Block.
