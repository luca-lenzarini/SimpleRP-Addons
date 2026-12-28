# [DXRP] Simple Mining — v0.1.0 (test)

## Scope
One temporary rock, one dedicated pickaxe, 100 HP, 25 damage per valid hit, $100 cash to the final hitter and 15 seconds until respawn. Minimum interval between valid hits: 0.55 s, shared per rock. No persistent inventory, merchant, map persistence or custom animations.

The model is a temporary crowbar and the rock is a developer cube. The pickaxe is a native DXRP Equipment prefab, but the click is handled by SimpleMiningSystem using DXRP's native Chat command transport. It does not implement a native melee swing or damage other players. The viewmodel references the existing DXRP pry bar as a provisional asset; no DXRP assets are copied into this project.

## Installation
1. Extract the Simple_Mining folder into your addons workspace (e.g. E:\S&box Addons). Open simple_mining.sbproj in s&box Editor.
2. Check that Assets/addons/simple_mining/simple_mining.dxaddon and Assets/simple_mining/equipment/w_pickaxe.prefab import. In the prefab verify Equipment and SkinnedModelRenderer are present; if the native viewmodel reference is missing, fix it in the inspector or test in third person. Publish as a new addon targeting DXRP. Do not reuse another addon's Workshop ID.
3. Claim/add the addon in the DXRP portal, add **Mining System** to Content, and add **Pickaxe (Prototype)** to the equipment content/loadout of the **Minerador** job. The script accepts that exact job name (case-insensitive), or the tag **Mining**. The pickaxe is in the Melee slot and is not intended for the market yet; avoid conflicting melee loadout items.
4. Assign the generated Manage permission (expected identifier simple-mining.manage) to your administrative rank; check the identifier in the portal. If necessary adapt RequiredPermissionIds in the CSX to match the actual registered identifier.
5. Add the newly published WorkshopId to the dedicated server configuration as you did for Simple Doors and restart/reload.
6. Check the log for [Simple Mining] v0.1.0 | configured.
7. As an administrator, look at flat ground and type /simpleminingrock. A gray cube appears. This is a temporary test placement (one rock per game session). Going to another map or restarting requires placing it again.
8. Switch to Minerador, equip Pickaxe, approach and click the rock four times, at least 0.55 s apart. Expect 75, 50, 25 HP messages, then a $100 wallet reward and a respawn after 15 s.
9. Check another job cannot mine, a miss / out of range does not count, another item cannot mine, and repeated hits while the rock is absent do not pay. On two clients, confirm the same shared rock and that only the final hitter receives a single reward.

## Debugging and fallback
- If clicking does not work, try /simplemininghit while holding the pickaxe and directly facing the nearby rock. The command has the same server validation, so it cannot pay without a valid equipped tool, job, distance, hit and cooldown.
- If the native Equipment prefab fails to import or equip: set AllowNativePryBar=true in Mining System config override, add DXRP's existing Pry Bar to the Minerador job's loadout, and retest. This still validates the entire loop; it uses DXRP's existing tool as a temporary fallback, with its usual behavior. Set false after fixing the custom prefab.
- Host logs differentiate spawn, successful payout and PayHost failure. Payment failures are not automatically retried to prevent accidental duplicate credits. This is a sandbox/test-only version; no durable payment ledger or production anti-abuse review.
- The script was checked with Roslyn against the local DXRP and S&box assemblies (regular C# wrapper with the engine's implicit logging import). The actual DXRP CSX sandbox, prefab build, client/server input, wallet API and visual alignment require a live test. No server was changed by creating this package.

## Blender asset handoff
Use FBX (binary). Export the selected mesh only; apply Rotation & Scale in Blender, use a clearly named material per region, and set the origin around the grip. For a first pass use Z up; verify orientation and units in ModelDoc (s&box uses inches); adjust import scale if necessary. Send the .blend source, .fbx, and texture PNGs separately (base color, normal, roughness, metallic). No baked animation or rig needed for a rigid placeholder tool.
Import into Assets/simple_mining/models/pickaxe/, create a .vmdl in ModelDoc, create/assign .vmat materials, then replace the SkinnedModelRenderer model in the world prefab and WorldModelPath in the addon manifest. The temporary native viewmodel will still show the crowbar until a custom viewmodel is built. Fine-tune the held model attachment/orientation in the editor.
