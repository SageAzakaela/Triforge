# Link in Animations

In Database, open **Advanced > Own looks** (the Animations page), then select **Link - whole frames** under Player. Link has a separate editor path from sprite/effect own looks.

## Supported editor work

- Browse 13 captured standing, walking, sword and spin samples. Capture keeps repeated pictures in their original order and records consecutive durations in 60ths of a second.
- Select a whole picture with the mouse and paint it in the existing Pixel Studio. The picture maps back into Link's indexed sheet; shared tiles can affect other poses. The existing database undo, redo, Cancel and game-data save paths apply.
- Preview the recorded sequence using Play/Pause, Previous/Next and a mouse-selectable step list. Add, remove or reorder captured pictures, change durations with the numeric spinner, or reset the sample. Different cropped pictures share the body's anchor in the preview.
- Preview order and duration edits exist only for this database window. They are labelled **preview only**, are discarded on closing, and never enter `GameDatabase.LinkData`, `LookModel`, PNG exports or Link's sheet. Reset restores captured timing; database Undo applies to saved sheet edits, not these preview experiments.

The capture uses the existing fixed sword/shield setup and is a finite recorded sample, including transitions, rather than a guaranteed seamless cycle or an exhaustive catalogue of every game state. Sword, shield and held-item pixels are visible but remain outside the body-sheet painting path. Palette selection stays on Link's sheet/colours page.

## API and game findings at base 0c2f974

| Capability | Owning implementation | Consequence |
| --- | --- | --- |
| Indexed Link graphics and palettes | `Triforge.Api/Services/LinkSprite.cs`, `LinkGraphics.Sprites.cs` | The existing sheet and `.zspr` workflow is supported. |
| True-colour Link/body and item sheets | `LinkGraphics.ApplyColors`, `ApplyItemColors`; `Triforge.Game/ZeldaGame/Extensions/LinkTrueColor.cs` | Recolours existing game tiles. `ApplyColors` explicitly retains the game's poses and animations. This change does not add a true-colour Link editor. |
| Select an existing body pose/step | `Triforge.Api/Services/PlayerCharacter.Game.cs`: `Pose`, `PoseStep`, `StepsOf`; `Triforge.Game/ZeldaGame/PlayerOam.cs` | Mods can choose built-in poses and steps. `PoseStep` clamps to the game's pose length. This is not a database animation replacement contract. |
| Draw arbitrary replacement Link art from a mod | `PlayerCharacter.IsHidden`, `Game.Graphics.DrawWorld`, frame events | Already possible with custom mod code. It is inaccurate to say arbitrary Link playback is impossible or always needs a new public API. |
| Declarative animation replacement in game data | `Triforge.Api/Runtime/GameDatabase.cs`, `Graphics/DatabaseLook.cs` | Sprite/effect looks have pictures, sequences and binding rules. `LinkData` has no equivalent look/animation data or playback binding. The editor must not claim its preview timing is applied to Link in the game. |

## Separate future runtime/database work

Reusable saved Link animations would need an agreed data contract and a runtime consumer: pose/state/facing bindings, frame origins, durations and loop/transition rules, original-art fallbacks, equipment/shadow handling, visibility/priority, and ownership/reset when projects or mods change. Existing hide/draw hooks could underpin this; whether a new public API is appropriate is a separate design decision. This editor-only change makes no API, game, host or installation changes and assigns no unsupported Link look fields.

## Local validation

Build with a .NET SDK that targets .NET 9.

```powershell
dotnet build src/Triforge.Editor/Triforge.Editor.csproj -m:1
```

Run `TriforgeEditor.dll --selftest <disposable-folder> --assets <fixture.dat> --linkanimations --maps a:2c`. The new flag forces a separate fixture copy before opening the editor. Tests cover capture order/durations, timing boundaries, anchors, actual headless mouse controls, the small-window layout, sheet painting/undo/redo/cancel and disposable save/read-back, sprite owner switching, and preview isolation.

`--database` was also run on a separate disposable copy to cover the pre-existing sprite/effect, Link PNG/`.zspr`, palette and game-data save workflows. Screenshots are under the ignored `local/` test folders, not committed. Headless rendering and editor/game-data checks do not constitute a native desktop playtest or installed-game validation.
