# The player character (investigator)

Installed in **all five levels** (`Game.unity` and the four `Room` scenes), with the same settings in each.

## How it fits together

| Part | What it does |
|---|---|
| `Player` (unchanged) | CharacterController, PlayerMotor and MouseLook. Speed, jump and mouse feel are the same as before. |
| `Investigator` prefab, child of Player | The full body, with the `PlayerAvatar` script. It tells the Animator what the player is doing. |
| `InvestigatorArms` prefab, child of Main Camera | The arms you see, with the `FirstPersonArms` script. Real arms bent to where `FloatingHand` puts the hands. |

In first person the head and full jacket only cast a shadow, so they can't block the camera. Looking down shows the
jacket, legs and shoes, and the arms join his shoulders. `PlayerAvatar.SetThirdPerson(true)` shows the whole body: the
cutscenes use it, and a third-person camera could too (turn off the `InvestigatorArms` object then).

## Animator (`Animations/Investigator.controller`)

- **Base layer:** Locomotion (idle, walk, jog by speed), In the air, Sit down, Seated, Stand up.
- **Hands layer** (upper body only): Interact, PickUp, Open, Typing, Phone.

The player moves at 5 m/s, so normal movement plays the jog. There is no separate run key and no separate turning
clip: the body turns with the player.

## Adjusting it

- **Hands at rest:** Main Camera > FloatingHand > Rest Offset / Rest Rotation.
- **Typing, looking-down and finger poses:** the `InvestigatorArms` prefab.
- **Body position behind the eyes:** the `Investigator` prefab > PlayerAvatar.
- **Colours:** `Assets/Characters/Investigator/Materials`.

## Using a different model

The scripts need a humanoid rig; the arms also expect the bone names and directions of the Quaternius Modular Men
pack. Another outfit from that pack: replace `Model/Suit.fbx`, delete `InvestigatorArms.prefab`
(it is made again), and run **Tools > Scam Sense > Rebuild Investigator Animations**. The tool keeps prefabs that already exist, so your
Inspector settings survive.

## Putting the old player back in a level

Delete `Investigator` and `InvestigatorArms`, switch `KidHoodie` back on, and on Main Camera > FloatingHand set Custom
Hand Model to `Assets/Models/Shared/FloatingHand.obj`, Build Placeholder on and Rest Offset to 0.32, -0.28, 0.6, Rest Rotation to -10, -15, 0 and Walk Pull In to -0.03, -0.05, -0.12. Set the
camera's near clip back to 0.3.

## Credits

Model: Quaternius, Ultimate Modular Men. Animations: Quaternius, Universal Animation Library (CC0, licence in
`Animations/UAL1_License.txt`). Relaxed idle, typing, phone and opening clips are made by the rebuild tool.
