# HighlandSongInputFix (keyboard ignored after using a gamepad)

[日本語](Readme_ja.md)

A small BepInEx plugin for A Highland Song by inkle.
With a gamepad connected, if you switch to the keyboard after using the gamepad, keys such as Enter, Tab, Z or Esc are ignored and the button prompts flicker. This plugin fixes that.

This is an unofficial mod and is not affiliated with inkle.
If something goes wrong, please remove the mod first and check whether it also happens in the unmodded game.

## How I found it (why I made it)
- I usually play with a gamepad. On the jump timing calibration screen right after launch, the keyboard prompts change to gamepad prompts as soon as you press a gamepad button, so I knew you could switch from the keyboard to the gamepad.
- While debugging my Japanese translation mod, I switched from the gamepad to the keyboard and found I could not play. Strictly speaking, the arrow keys and Space worked, and only while I was walking left or right with the arrow keys did Tab (open the menu) and Enter (interact) work too.

## In the original game
- With a gamepad connected, if you switch to the keyboard after using the gamepad, keys such as Enter, Tab, Z or Esc do nothing while you stand still, and the button prompts flicker between gamepad and keyboard.
- The arrow keys (walk) and Space (jump) still work, and other keys work while you are walking.

## Cause (what the game does)
- A key press makes the game switch to keyboard prompts and clear the input state.
- On the next frame the still-connected gamepad becomes the "last used device" again, and the game switches back to gamepad prompts without checking whether the gamepad has any input, clearing the input state again. This repeats every frame while the key is held, so the key press is wiped out.
- The arrow keys and Space work because the game only counts an action as keyboard use when its pressed state differs from the move action's, and never counts move or jump (so the prompts do not switch and the input is not cleared). While you are walking, Enter and the others have the same "pressed" state as move, so they are not counted either, the input is not cleared, and they work.

## What this mod does
- While keyboard prompts are shown, it does not switch back to a gamepad that has no input. Touching the gamepad switches back to gamepad prompts as before (since 0.2.1, any control works, including LB/RB, the D-pad and the triggers).
- It also switches to keyboard prompts when you walk with the keyboard (in the original game, walking or jumping alone never switches the prompts).
- Settings (`BepInEx/config/a.highlandsong.inputfix.cfg`)
  - `FixFlicker` (default true): do not switch back to a gamepad that has no input.
  - `KeyboardMove` (default true): switch to keyboard prompts when you walk with the keyboard.
  - `Log` (default true): write to the BepInEx log when a fix takes effect (first 50 times only).

## Not changed by this mod / known points
- Turning journal pages is unchanged. With or without the mod:
  - Holding the gamepad's left stick turns pages continuously. Each input that arrives during a page turn speeds it up by 0.5x (up to 6x). Once a turn becomes shorter than the hold-repeat interval (0.1 s), no input arrives mid-turn any more, so 1 second after the last speed-up it drops back to 1x and then speeds up again (worked out from the values in the game code).
  - Holding an arrow key turns pages in fits and starts. The game also clears the keyboard's input state on every page turn, so now and then it looks like a fresh key press and waits the 0.8 s before the first repeat (my guess).
  - I am considering fixing this in another small mod.
- If a gamepad stick rests noticeably tilted (more than 20%) or a trigger stays partly pressed, the gamepad counts as having input and the prompts switch back to it even while you use the keyboard (small stick noise is ignored, because the input library treats anything under 20% as zero).
- If the gamepad has not been used at all since launch, its very first press may be ignored. This is the original game's behaviour (it clears the input when the active device changes); this mod does not change it.

## Installation
1. Install [BepInEx 5](https://github.com/BepInEx/BepInEx/releases) (x64; tested with 5.4.23) into the game folder.
2. Start the game once and quit, so that the `BepInEx/plugins` folder is created.
3. Extract the zip from [Releases](../../releases) into the game folder (`BepInEx/plugins/HighlandSongInputFix.dll` in the zip goes into the game's `BepInEx/plugins/`).
4. To uninstall, delete `BepInEx/plugins/HighlandSongInputFix.dll`.

## Building from source
- You need the .NET SDK and the game with BepInEx installed. No game files are included in this repository; they are referenced from the game folder at build time ([Directory.Build.props](Directory.Build.props)).
- Command: `dotnet build -c Release`. The dll is written to `bin/Release/`.
- If the game is installed elsewhere, add `-p:GameDir="D:\SteamLibrary\steamapps\common\A Highland Song"`.

## Tested with
- A Highland Song (Steam, Windows), Unity 2021.3.27f1, BepInEx 5.4.23.6
- Tested with both a gamepad and a keyboard.

## Related
- [HighlandSongJa](https://github.com/wawon012345-cmd/HighlandSongJa): unofficial Japanese translation mod
- [HighlandSongAltControlsFix](https://github.com/wawon012345-cmd/HighlandSongAltControlsFix): fixes the "Alternative gamepad controls" checkbox flipping on and off
- This mod works without the Japanese translation mod.

## License
MIT License (see [LICENSE](LICENSE)). A Highland Song and its assets belong to inkle. This repository does not contain any game files.
