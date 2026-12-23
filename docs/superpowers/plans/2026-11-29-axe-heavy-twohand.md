# Axe as a Heavy Two-Handed Weapon — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Make the axe (`Axe_ds(1)_low`, `currentWeapon == 3`) a visually larger, two-handed, slow-but-hard-hitting weapon that cannot block.

**Architecture:** One scene scale change plus per-weapon multipliers and a two-hand grip pose in `PlayerController.cs`. The attack path, animation clips, trail, and input bindings stay shared; the axe is differentiated by multipliers and a left-arm pose applied in `LateUpdate` after the existing arm poses.

**Tech Stack:** Unity 6000.0.78f1, URP, C#, legacy Input Manager, Animator on the first-person arms.

**Spec:** `docs/superpowers/specs/2026-11-29-axe-heavy-twohand-design.md`

## Global Constraints

- No wind-up / hold-to-raise for the axe; no new animation clips.
- Do not change sword, katana, or bow behaviour or their tuning values.
- `currentWeapon` indices (0 sword, 1 bow, 2 katana, 3 axe) and input bindings stay unchanged.
- Do not rename or delete existing scene objects; do not touch fog, merlon colliders, `attackLayer`, or the charge/`swordRaise*`/`chargedSwingMultiplier` system.
- No git commits. Save Unity state with `SaveScenes()` and `SaveAssets()` instead.
- After editing any `.cs`: `editor | call RefreshAssets()`, wait ~13 s, then query console `logType == "Error"` and require zero new errors (ignore `HubConnection`, `SocketException`, `auth code`).
- Before leaving play mode: `editor | set isPlaying = false`, then wait ~6 s.
- Values are tuned in play mode, then written back to the scene component with `script-execute` + `EditorUtility.SetDirty` and saved.

## Review Focus

- **Axe clipped by the near plane:** a 1.5× axe may poke into the camera when idle. Expected: it reads big without clipping the view or the hands.
- **Detached left arm:** if the grip point is out of reach, the forearm can look stretched or shortened. Expected: the hand reaches the handle without visible deformation.
- **Chain/charge damage rounding:** axe base 2 means third chain hit ≈ 3 and a fully charged hit = 6. Expected: heavy, not one-shotting 3 HP enemies on a normal hit.
- **Buffered input under the longer cooldown:** `attackBuffered` can queue the next swing while `ResetAttack` is delayed. Expected: no stuck or double-fired swings.
- **Sprint + axe attack speed:** `SetAnimations` sets `animator.speed` from sprint every frame. Expected: the axe attack stays slow even while sprinting.

---

### Task 1: Scale the axe up in the scene

**Files:**
- Modify: `Assets/Scenes/Main.unity` (via RQL on `Axe_ds(1)_low`)

**Interfaces:**
- Consumes: nothing.
- Produces: `Axe_ds(1)_low` localScale `(0.975, 0.975, 0.63)` for later grip tuning.

- [ ] **Step 1: Apply the scale**

Run `rql-mutate`:

```
objects | where name == "Axe_ds(1)_low" | set transform.localScale = "(0.975, 0.975, 0.63)"
```

Expected receipt: one changed row, old `(0.65, 0.65, 0.42)`.

- [ ] **Step 2: Enter play mode and screenshot the idle axe**

Run `editor | set isPlaying = true`, wait 8 s, then `script-execute`:

```csharp
System.IO.File.WriteAllBytes("/tmp/opencode/axe_big_idle.png", UnityEngine.ScreenCapture.CaptureScreenshotAsTexture().EncodeToPNG());
```

Wait 2 s, read the PNG.

Expected: axe visibly larger than before, not clipping the camera, hands still visible.

- [ ] **Step 3: Leave play mode**

`editor | set isPlaying = false`, wait 6 s.

- [ ] **Step 4: Save**

`editor | call SaveScenes()` then `editor | call SaveAssets()`.

Expected: scene not dirty afterwards.

---

### Task 2: Heavy attack stats and whoosh

**Files:**
- Modify: `Assets/Scripts/PlayerController.cs` (fields near `:44-48`; `SetAnimations` `:1247`; `PerformSwordAttack` `:1659` and `:1665` and `:1697`)

**Interfaces:**
- Consumes: Task 1's scaled axe.
- Produces: `public float axeDamageMultiplier`, `axeCooldownMultiplier`, `axeSwingSpeed`, `axeSwingPitch` (all public serialized, defaults `2`, `1.6`, `0.65`, `0.85`).

- [ ] **Step 1: Add the serialized fields**

After `public GameObject axeWeapon;` (`:48`) add:

```csharp
[Header("Axe (heavy, two-handed)")]
[Tooltip("Damage multiplier applied while the axe is equipped.")]
public float axeDamageMultiplier = 2f;
[Tooltip("Attack cooldown multiplier while the axe is equipped.")]
public float axeCooldownMultiplier = 1.6f;
[Tooltip("Animator playback speed for axe attack clips.")]
[Range(0.3f, 1f)]
public float axeSwingSpeed = 0.65f;
[Tooltip("Whoosh pitch for axe swings.")]
public float axeSwingPitch = 0.85f;
```

- [ ] **Step 2: Multiply the damage**

In `PerformSwordAttack`, replace the `currentAttackDamage = ...` assignment with:

```csharp
float weaponMultiplier = currentWeapon == 3 ? Mathf.Max(1f, axeDamageMultiplier) : 1f;
currentAttackDamage = Mathf.Max(1, Mathf.RoundToInt(
    attackDamage * weaponMultiplier * chainMultiplier * Mathf.Lerp(1f, Mathf.Max(1f, chargedAttackDamageMultiplier), lastAttackCharge)));
```

- [ ] **Step 3: Scale the cooldown**

Replace `Invoke(nameof(ResetAttack), attackSpeed);` with:

```csharp
float attackCooldown = attackSpeed * (currentWeapon == 3 ? Mathf.Max(1f, axeCooldownMultiplier) : 1f);
Invoke(nameof(ResetAttack), attackCooldown);
```

- [ ] **Step 4: Slow the attack animation**

In `SetAnimations`, after `float animationSpeed = isSprinting ? Mathf.Max(1f, sprintAnimationMultiplier) : 1f;` add:

```csharp
if (attacking && currentWeapon == 3)
    animationSpeed *= Mathf.Clamp(axeSwingSpeed, 0.3f, 1f);
```

- [ ] **Step 5: Lower the whoosh pitch**

Replace the `float basePitch = ...` line with:

```csharp
float basePitch = currentWeapon == 2 ? 1.06f : (currentWeapon == 3 ? Mathf.Clamp(axeSwingPitch, 0.5f, 1.5f) : 0.96f);
```

- [ ] **Step 6: Compile and check the console**

`editor | call RefreshAssets()`, wait 13 s, then `console | where logType == "Error" | sort sequence desc | first 10`.

Expected: no new errors.

- [ ] **Step 7: Verify damage and cooldown in play mode**

`editor | set isPlaying = true`, wait 8 s, then `script-execute`:

```csharp
var pc = UnityEngine.Object.FindFirstObjectByType<PlayerController>();
pc.EquipWeapon(3);
var f = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
pc.Attack();
var dmg = (int)typeof(PlayerController).GetField("currentAttackDamage", f).GetValue(pc);
var attacking = (bool)typeof(PlayerController).GetField("attacking", f).GetValue(pc);
return $"dmg={dmg} attacking={attacking}";
```

Expected: `dmg=2 attacking=True`. Then wait 1.0 s and re-read `attacking`; expected still `True` (1.6 s cooldown), proving the cooldown is longer than the sword's 1.0 s. Then wait another 1.0 s, call `pc.Attack()` again, and read `currentAttackDamage`; expected `3` (chain step 2: `2 × 1.35` rounded), confirming the chain multiplies on top of the axe multiplier.

- [ ] **Step 8: Leave play mode**

`editor | set isPlaying = false`, wait 6 s.

---

### Task 3: The axe cannot block

**Files:**
- Modify: `Assets/Scripts/PlayerController.cs:448-456` (`UpdateBlockInput`)

**Interfaces:**
- Consumes: nothing.
- Produces: `IsBlocking` stays `false` whenever `currentWeapon == 3`.

- [ ] **Step 1: Exclude the axe**

In `UpdateBlockInput`, add `&& currentWeapon != 3` after `&& IsMeleeWeapon`:

```csharp
bool wantsBlock = blockEnabled
    && IsMeleeWeapon
    && currentWeapon != 3
    && !isKicking
    && !isSwitchingWeapon
    && !attacking
    && !isChargingSword
    && Input.GetMouseButton(1);
```

- [ ] **Step 2: Compile and check the console**

`editor | call RefreshAssets()`, wait 13 s, console error query as in Task 2 Step 6.

Expected: no new errors.

- [ ] **Step 3: Verify in play mode**

`editor | set isPlaying = true`, wait 8 s. Equip the axe (`pc.EquipWeapon(3)`), hold RMB in the Game View, and screenshot. Expected: no guard pose and no block; then equip the sword and hold RMB — the guard pose still appears. Leave play mode and wait 6 s.

---

### Task 4: Two-handed grip

**Files:**
- Modify: `Assets/Scripts/PlayerController.cs` (fields near `:102-115`; `LateUpdate` `:421-438`; new method after `UpdateBowPose`)

**Interfaces:**
- Consumes: `wristL`, `wristR`, `upperL`, `upperR`, `lowerL`, `lowerR`, `fingerBonesL`, `fingerBonesR`, `MirrorQuaternionX`, `axeWeapon` (all existing).
- Produces: `public Vector3 axeGripLocalPos`, `public Vector3 axeGripLocalEuler`, `public float axeGripMaxStretch`, `private float axeGripBlend`, `void UpdateAxeTwoHandPose()`.

- [ ] **Step 1: Add the grip fields**

Next to `private float bowAimBlend = 0f;` (`:115`) add:

```csharp
[Header("Axe Two-Hand Grip")]
[Tooltip("Grip point on the axe, in the axe's local space.")]
public Vector3 axeGripLocalPos = new Vector3(0f, 0.18f, 0f);
[Tooltip("Left wrist rotation at the grip point, in the axe's local space.")]
public Vector3 axeGripLocalEuler = new Vector3(0f, 0f, 0f);
[Tooltip("Maximum distance the left hand may be pulled from the left elbow (m).")]
public float axeGripMaxStretch = 0.2353f;
float axeGripBlend;
```

- [ ] **Step 2: Write the pose method**

Add after `UpdateBowPose()`:

```csharp
void UpdateAxeTwoHandPose()
{
    if (axeWeapon == null) return;
    if (wristL == null || wristR == null || lowerL == null || upperL == null) SetupWeaponReferences();
    if (wristL == null || wristR == null || lowerL == null || upperL == null) return;

    bool active = currentWeapon == 3 && axeWeapon.activeInHierarchy && !isSwitchingWeapon && !isKicking;
    axeGripBlend = Mathf.MoveTowards(axeGripBlend, active ? 1f : 0f, Time.deltaTime / 0.12f);
    if (axeGripBlend <= 0.001f) return;

    // Mirror the right arm so the left hand starts near the axe.
    upperL.localRotation = Quaternion.Slerp(upperL.localRotation, MirrorQuaternionX(upperR.localRotation), axeGripBlend);
    lowerL.localRotation = Quaternion.Slerp(lowerL.localRotation, MirrorQuaternionX(lowerR.localRotation), axeGripBlend);
    wristL.localRotation = Quaternion.Slerp(wristL.localRotation, MirrorQuaternionX(wristR.localRotation), axeGripBlend);
    for (int i = 0; i < fingerBonesR.Count && i < fingerBonesL.Count; i++)
        fingerBonesL[i].localRotation = Quaternion.Slerp(fingerBonesL[i].localRotation, MirrorQuaternionX(fingerBonesR[i].localRotation), axeGripBlend);

    // Aim the forearm at the grip, then place the wrist at forearm length along it.
    Vector3 elbow = lowerL.position;
    Vector3 gripWorld = axeWeapon.transform.TransformPoint(axeGripLocalPos);
    Vector3 toGrip = gripWorld - elbow;
    if (toGrip.sqrMagnitude < 0.000001f) return;

    // LowerArm.L's local +Y points at the wrist (the bow code sets wristL.localPosition = (0, 0.2353, 0)).
    Quaternion aim = Quaternion.FromToRotation(lowerL.TransformDirection(Vector3.up), toGrip.normalized) * lowerL.rotation;
    lowerL.rotation = Quaternion.Slerp(lowerL.rotation, aim, axeGripBlend);

    Vector3 handTarget = elbow + toGrip.normalized * Mathf.Clamp(toGrip.magnitude, 0f, Mathf.Max(0.01f, axeGripMaxStretch));
    wristL.position = Vector3.Lerp(wristL.position, handTarget, axeGripBlend);
    Quaternion gripRot = axeWeapon.transform.rotation * Quaternion.Euler(axeGripLocalEuler);
    wristL.rotation = Quaternion.Slerp(wristL.rotation, gripRot, axeGripBlend);
}
```

- [ ] **Step 3: Call it from `LateUpdate`**

Inside the `if (IsMeleeWeapon)` block, after `UpdateSwordChargePose();`, add:

```csharp
UpdateAxeTwoHandPose();
```

- [ ] **Step 4: Compile and check the console**

`editor | call RefreshAssets()`, wait 13 s, console error query.

Expected: no new errors.

- [ ] **Step 5: Tune by screenshot**

`editor | set isPlaying = true`, wait 8 s, equip the axe, and capture idle + mid-swing screenshots with the same `CaptureScreenshotAsTexture` snippet. Adjust `axeGripLocalPos` and `axeGripLocalEuler` on the component in play mode until the left hand sits on the handle in both poses. Iterate at most three times.

Expected: the left hand is on the handle, the forearm is neither stretched nor shortened, and the left arm returns to normal after switching to the sword (capture that too).

- [ ] **Step 6: Persist the tuned values to the scene**

Leave play mode and wait 6 s, then `script-execute` with the tuned numbers:

```csharp
var pc = UnityEngine.Object.FindFirstObjectByType<PlayerController>();
pc.axeGripLocalPos = new UnityEngine.Vector3(0f, 0.18f, 0f); // replace with tuned values
pc.axeGripLocalEuler = new UnityEngine.Vector3(0f, 0f, 0f);  // replace with tuned values
UnityEditor.EditorUtility.SetDirty(pc);
UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(pc.gameObject.scene);
return pc.axeGripLocalPos.ToString();
```

- [ ] **Step 7: Save**

`editor | call SaveScenes()`, `editor | call SaveAssets()`.

---

### Task 5: Full verification

**Files:**
- Modify: none (verification only)

**Interfaces:**
- Consumes: Tasks 1–4.
- Produces: a verified, saved state.

- [ ] **Step 1: Play test**

`editor | set isPlaying = true`, wait 8 s. Equip the axe; confirm: bigger axe, both hands on the handle, slow swing, no guard on RMB, 3 HP enemy dies in two normal hits. Switch to sword and katana and confirm both are unchanged (speed, damage, guard). Kill an enemy and confirm the drop/ragdoll still work.

- [ ] **Step 2: Stress the cooldown and sprint interaction**

Still in play mode with the axe: click attack repeatedly at max rate for ~5 s. Expected: no stuck swing, no double-fired hit, and each swing starts only after the previous one finishes. Then hold Shift and attack. Expected: the axe swing stays slow (sprint does not cancel the slowdown).

- [ ] **Step 3: Screenshot evidence**

Capture idle with axe, mid-swing, and after switching to sword.

- [ ] **Step 4: Console check**

Query console errors; expected zero new errors.

- [ ] **Step 5: Leave play mode and save**

`editor | set isPlaying = false`, wait 6 s, `SaveScenes()`, `SaveAssets()`; confirm the scene is not dirty.
