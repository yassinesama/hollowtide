# Hero — Blender build notes

Use the turnaround for body proportions and costume; the action sheet only for posing. It drifts toward a taller body and omits the fur collar and orange scarf: retain both from the turnaround. Build flat-shaded bevelled cubes, wedges and 6–8-sided cylinders; solid materials, no textures.

H = bare head height. Target total height 4.5 H, shoulder width 2.3 H. Dimensions below are approximate; overlapping clothing does not add to total height.

| Separate pieces | Size in H | Pivot / parent |
|---|---|---|
| Head; nose wedge; beard wedge | Head 1 tall × 0.85 wide; beard 0.35 tall | Neck at skull base; nose and beard follow head |
| Hood shell | 1.15 tall × 1.1 wide | Head / neck |
| Chest / leather jerkin | 1.25 tall × 1.7 wide × 0.8 deep | Lower spine above waist; chest twist |
| Pelvis; belt; two pouch blocks | Pelvis 0.5 tall × 1.25 wide; belt 0.18 tall; pouches 0.35 tall | Root at pelvis; belt and pouches follow pelvis |
| Apron front and two side flaps | 0.65 tall | Waist hinges; tilt away from thighs |
| Upper arms, left/right | Each 0.7 long × 0.5 thick | Shoulder ball joints |
| Forearms; separate cuff blocks | Each forearm 0.65 long × 0.45 thick | Elbow hinges with forearm twist; cuffs follow forearms |
| Hands; thumb and curled finger blocks | Each hand 0.45 long × 0.35 wide | Wrist; thumb base and finger base hinges for closed grips |
| Thighs, left/right | Each 0.65 long × 0.55 thick | Hip ball joints |
| Shins, left/right | Each 0.6 long × 0.45 thick | Knee hinges |
| Boots; cuff rings | Each boot 0.5 tall × 0.55 wide × 0.8 long | Ankle; cuffs follow shins |
| Short cloak: back panel and two shoulder panels | Back 1.1 long; total span 2.3 | Upper chest; shoulder panels hinge above arms |
| Fur collar: 6–8 large wedges; small scarf wedge | Collar span 2.1; scarf 0.35 tall | Upper chest, clear of head rotation |

Palette (base material targets, not sampled lighting): ochre cloth `#C88A2C`; leather `#795033`; boots/belt/beard `#4C3020`; cream fur/sleeves `#E7CE9E`; skin `#DDA16C`; warm wood `#966035`; ash handle/bolts `#CDB784`; iron `#494540`; buckle `#B89960`; sole ember accent, scarf `#E96518`. No blue.

## Prop sockets

- Crossbow: stock about 1.6 H long, wooden limb 1.8 H wide. Right-hand socket on grip behind trigger; left-hand socket under fore-stock, about 0.55 H forward. Align stock butt to right shoulder. Parent weapon to right hand; left hand follows weapon socket with IK. For reload, plant stirrup at foot and move both hands to string/cord sockets. Stow diagonally across back on an upper-spine socket, stock toward right shoulder, bow toward left hip; offset beyond cloak.
- Axe: ash handle 1.8 H long, single iron head about 0.65 H across. Right-hand grip 0.2 H from handle butt; left grip 0.6 H from butt for mid-strike. Both palms enclose handle, thumbs opposing fingers; parent to right hand and constrain left hand to its socket. Belt hook at right rear hip holds handle just below head, head up and blade outward, handle down. This keeps the long handle clear of the knee; use this stow orientation even though the action drawing hangs it differently.
- Quiver: 0.6 H tall at left hip, parented to pelvis; five bolt tops exposed. Keep right hip free for axe.

## Generation record

Built-in image tool, exactly three calls using the three supplied prompts verbatim. Turnaround and action images saved. Weapons call returned `moderation_blocked` (output category `illicit`), with no image; `hero_weapons.png` is therefore absent. No retry made under the one-call-per-picture constraint.
