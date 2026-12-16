# How the code works

Unity **7000.0.0b1**, URP 17.7, Input System, UI Toolkit. C# 14 on .NET 10. No uGUI, no textures, no prefabs with logic, one scene. `Game` builds the whole world in code from `Resources/Lib` (all models by name, all materials).

```
game/Assets/Scripts/   Core    rules, money, chores, saving, sound, the conductor (Game), the test pilot
                       Ball    the ball: field of distances, meshing, straps, tension, loose yarn
                       Player  controls (keys, pad, touch, bot), the body, the hands, things to use
                       World   daylight, effects, the town, stations, events, lost things, rockets
                       Critters, Story, UI
game/Assets/Shaders/   every surface is procedural. Town.hlsl = light, haze, noise. Yarn.hlsl = the inside of the ball
game/Assets/Editor/    Setup (settings, library, scene), Imports, Build, PlayTest
art/  audio/           Blender and Python sources of every model and sound
```

## A strap, from marked to basket
* `Ball/Straps.cs` knows where every strap lies, how it was hurt and which one is marked. `Ball/Lay.cs` is the table of twines: strands, twist, colours. Straps that cross are of different twines.
* From afar all straps are flat ribbons with strands drawn on them (`Ball/Ribbons.cs`, `Twine.shader`). `Ball/StrapStage.cs` picks the near ones, and those become real strands (`StrapView.cs`, the Burst job in `Strands.cs`, `Strand.shader`, the frayed ends in `Fray.shader`). Both looks read the same table and `Rope.hlsl`, so the change does not show.
* A strand's shape is a formula of time, never a simulation: bitten ends, halves that hang, the pull that winds up into a ball (`Clew.shader`). `Ball.Snip` wears a strap down, `Ball.Pull` takes it off, `Ball/Loose.cs` has the little balls that come out.
* `Player/Hands.Target.cs` decides the one strap that buttons work on, and everything that points at it asks there: the chalk line (`Ball/Outline.cs`), the ring and the hand (`UI/HudAim.cs`), Dot's lessons (`Core/Guide.cs`). What is marked is what gets cut. The shears, the pulling glove and the catching basket are `Hands.Shears.cs`, `Hands.Yank.cs` and `Hands.Catch.cs`.

## Conventions
* Metres. The ball's centre is `Ball.Centre` (0, 8.4, 0), radius 9. +Z is north, the road is at z = -49.5. Nobody can walk farther than 54 m from the middle.
* Models: the front is +Z in Unity. A point (x, y, z) in a Blender model file is **(-x, z, -y)** in the model's Unity space. Parts are child transforms with their pivot where they turn: `Lib.Part(root, "needle")`. A turn around Blender Z is a turn around Unity Y, Blender X stays X (mirrored sign), Blender Y becomes Z.
* `Lib.Make(name, parent, material)` never returns null. `Lib.Has(name)` tells whether art exists. `Town.I.Put(model, at, yaw, solid)` places scenery; solid things get mesh colliders on `Layers.Solid`, which is what the player collides with. Moving solid things: set the transform every frame, and call `Player.I.Carry(delta)` if the player stands on them.
* Everything talks through `Bus` (events) and `Game.I.Save` / `Game.I.Econ`. Raise `Bus.Did(deed, detail, amount)` for everything a chore may count. Unsubscribe in OnDestroy.
* `Game.Playing` is true only while the player is in charge. Helpers, events and timers must stand still when it is false (panels, scenes, pause). Scripted scenes set `Game.I.Scene = true` and `Player.I.Frozen = true` and give both back.
* `Game.Light` is true on phones and in low quality: make less of everything. The game must run in a browser (WebGL2, one thread) and on phones: no allocations per frame, no threads, no reflection, no `async` void timers, no more than about eight point lights near the player (`DayLight.AddLamp`).
* Statics survive play mode: reset them with `[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]`.
* Things you can use: `Interactable.On(gameObject, localOffset, () => prompt or null, () => action, reach, holdSeconds)`. Things you can hit: implement `IHittable` and add yourself to `Hittables.All`.
* Sound: `Sfx.Play("name", position or null, volume)`, `Sfx.Loop("name", volume, pitch, position)` every frame. Names are the files `sfx_<name>` in `Resources/Audio` without `_1`, `_2`.
* Effects: `Fx.Dust, Strands, Sparks, Glow, Puff, Confetti, Sparkle, Boom`.
* Panels: subclass `Page`, build the elements in the constructor, refresh them in `Open`. `Ui.Open(Panel.Shop)`, `Ui.Close()`. Style with USS classes. Everything must work with mouse, touch and gamepad (focusable buttons).
* Text: `Content.cs` holds the words and numbers. Dry, warm, short. No exclamation marks unless somebody is shouting.
* Style: formatted with CSharpier (`game/.csharpierrc.json`), a doc comment on every class and every public member that is not obvious, no regions, no TODOs, no dead code.

## Testing without a window
`tools/unity.sh BigTangle.EditorTools.Setup.Run` compiles, rebuilds the library and the scene. `tools/play.sh look,holes` enters play mode, lets the pilot run scenarios and writes pictures to `build/shots`. Scenarios live in `Core/Pilot.*.cs` (a partial class): register with `All["name"] = p => p.Method()` and use `Fresh()`, `Film(from, at)`, `Shot("name")`, `Hour(18)`, `Wait(seconds)`, `Check(ok, "what")`, `Controls.Bot` to press buttons. Cutting has its own: `snips` (pictures of every step), `aims*` (what gets marked), `strands*` (how it looks), `shears*` (the hands), `mix*` (all of it, the way a newcomer meets it).
