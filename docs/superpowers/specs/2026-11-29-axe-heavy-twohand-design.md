# Axe as a heavy two-handed weapon — design

Date: 2026-11-29
Status: awaiting approval
Scope: small change (one script + one scene value)

## Intent

The axe (`Axe_ds(1)_low`, `currentWeapon == 3`) should read and feel like a heavy
weapon: visibly bigger, gripped with both hands, slower to swing, harder per hit,
and unable to block. It must stay clearly distinct from the sword and katana.

Why: the user wants a heavy-weapon fantasy, not a reskinned sword. Today the axe
is mechanically identical to the sword/katana (same damage, same cooldown, same
block) and is held one-handed in `Wrist.R` only.

## Goals

- Axe is visually larger.
- Left hand visibly holds the axe handle (two-handed grip), including during swings.
- Axe swings slower and hits harder than the sword/katana.
- Axe cannot guard (RMB does nothing while the axe is equipped).
- Existing weapon switching, charge/chain system, trail, and audio still work.

## Non-goals

- No new animation clips or new models; reuse `Attack 1` / `Attack 2` at a lower
  playback speed.
- No wind-up / hold-to-raise for the axe (explicit existing constraint).
- No knockback / stagger changes (that was the rejected option C).
- No shop, economy, or drop changes.
- No changes to sword, katana, or bow behaviour.

## Constraints

- `currentWeapon` indices and input bindings stay as they are.
- All visual tuning must be verifiable with screenshots; the grip must not look
  detached (forearm must not visibly stretch).
- Scene edits must be saved (`SaveScenes()` / `SaveAssets()`).

## Approaches considered

1. **Scene scale + per-weapon multipliers in `PlayerController`** (chosen).
   Cheapest, no new assets, keeps one attack code path, tunable via serialized
   fields.
2. **Dedicated axe animation clips** — rejected: new animation work, and the arm
   rig is shared across weapons; would also need blend logic.
3. **Replace the axe with a newly generated model** — rejected: the user asked to
   make the existing axe bigger, and a new model would need re-rigging to the
   wrist and re-tuning.

## The how

Scene:
- `Axe_ds(1)_low` localScale ×1.5: `(0.65, 0.65, 0.42)` → `(0.975, 0.975, 0.63)`.
  Viewmodel only; hit detection uses `attackDistance`/`attackAngle`, so reach is
  unchanged.

`Assets/Scripts/PlayerController.cs`:
- New serialized fields: `axeDamageMultiplier` (default 2), `axeCooldownMultiplier`
  (default 1.6), `axeSwingSpeed` (default 0.65), `axeSwingPitch` (default 0.85),
  plus two-hand grip offsets (`axeGripLocalPos`, `axeGripLocalEuler`).
- `PerformSwordAttack`: multiply `currentAttackDamage` by `axeDamageMultiplier`
  when `currentWeapon == 3`; scale the `Invoke(ResetAttack, attackSpeed)` cooldown
  by `axeCooldownMultiplier`.
- Attack animation speed: play `Attack 1` / `Attack 2` at `axeSwingSpeed` while
  the axe is equipped, and restore normal speed otherwise (applied where
  `animator.speed` is set so sprint handling is preserved).
- `UpdateBlockInput`: add `&& currentWeapon != 3` so the axe cannot guard.
- New `UpdateAxeTwoHandPose()` called from `LateUpdate` (after the existing pose
  updates) only when the axe is active and the player is not switching, kicking,
  or dead. It mirrors the right-arm pose onto the left arm (same technique the
  bow already uses), then places `Wrist.L` on a grip point on the axe handle,
  clamped to the left forearm length so the arm never visibly stretches, and
  restores the left wrist when the axe is unequipped.
- Attack whoosh pitch for the axe uses `axeSwingPitch`.

Left to the builder (tune by screenshot and play test): exact grip position /
rotation, and the final values of scale, cooldown, swing speed, and damage.

## Verification

- Compile with 0 console errors.
- Screenshots: idle with axe, mid-swing, and axe unequipped (left arm restored).
- Play test: 3 HP enemy dies in 2 axe hits; axe cooldown and swing visibly slower
  than the sword; RMB does not guard with the axe; sword/katana/bow unchanged.
