// HighlandSongInputFix — キーボードとゲームパッドを両方つないでいるとき、キーボードのキーが効かず、ボタンの表示がパタパタする不具合を直す MOD
// HighlandSongInputFix — Fixes keyboard keys being ignored and the button prompts flickering when a gamepad is also connected
//
// [日本語]
//  起きること（元のゲーム）:
//   パッドを使ったあとにキーボードに持ち替えると、止まっているときは Enter・Z・Esc などが効かず、ボタンの表示がパッドとキーボードの間でパタパタする。
//   カーソルキー（歩く）と Space（ジャンプ）は効く。歩いている間は Enter なども効く。
//  原因:
//   1. キーを押すと、ゲームはキーボード表示にして入力の状態を消す（GameInput.UpdateInputType → SetActiveInputType → InputManager.ClearInputState）。
//      次のフレームで、つながっているパッドが InControl の「最後に使った機器」に戻ると、ゲームはそのパッドに入力があるかを見ずにパッド表示にし
//      （GameInput.OnActiveDeviceChanged → RefreshActiveDevice）、また入力を消す。キーを押している間これが毎フレーム続く。
//   2. UpdateInputType は「その操作の押された状態が、移動の押された状態と違う」操作だけをキーボードの操作として数える
//      （(bool)action != (bool)mapping.move）。ジャンプも除かれる。そのため:
//      - 歩く・ジャンプだけではキーボード表示にならない（入力も消されないので効く）。
//      - 歩いている間は、Enter なども移動と同じ「押された」なので数えられず、入力が消されないので効く。
//  直し:
//   A（FixFlicker）: 表示がキーボードのとき、最後に使った機器になったパッドのどの操作にも入力が無ければ、OnActiveDeviceChanged を通さない。
//      パッドを実際に触ったときは、ゲームの UpdateInputType がそのままパッド表示に戻す。
//   B（KeyboardMove）: 表示がパッドのとき、左右上下の操作がキーボードから押され、パッドに入力が無ければ、キーボード表示にする。
//   C（FixFlicker と一緒に働く）: 表示がキーボードのとき、パッドのどれかの操作（LB・RB・十字キーなども）に入力があればパッド表示に戻す。
//      ゲームの UpdateInputType は InControl の AnyButtonIsPressed（A・B・X・Y などだけで LB・RB が入らない）とスティックしか見ないので、
//      直し A でパッドへの切り替えを止めたあと LB・RB だけを押すと、操作は効くのに表示がキーボードのまま残っていた（0.2.0 の不具合）。
//  言語や日本語化の MOD とは関係なく使える。
//
// [English]
//  What happens (in the original game):
//   After using a gamepad, if you switch to the keyboard, keys such as Enter, Z or Esc do nothing while standing still, and the button prompts
//   flicker between gamepad and keyboard. The arrow keys (walk) and Space (jump) still work, and other keys work while you are walking.
//  Cause:
//   1. A key press makes the game switch to keyboard prompts and clear the input state (GameInput.UpdateInputType → SetActiveInputType →
//      InputManager.ClearInputState). On the next frame the connected gamepad becomes InControl's "active device" again, and the game switches
//      back to gamepad prompts without checking whether the gamepad has any input (GameInput.OnActiveDeviceChanged → RefreshActiveDevice),
//      clearing the input again. This repeats every frame while the key is held.
//   2. UpdateInputType only counts an action as keyboard use when its pressed state differs from the move action's pressed state
//      ((bool)action != (bool)mapping.move); jump is also excluded. So:
//      - Walking or jumping alone never switches to keyboard prompts (and the input is not cleared, so it works).
//      - While walking, Enter etc. have the same "pressed" state as move, so they are not counted, the input is not cleared, and they work.
//  Fix:
//   A (FixFlicker): while keyboard prompts are shown, skip OnActiveDeviceChanged when the new active gamepad has no button or stick input.
//      When you actually touch the gamepad, the game's own UpdateInputType switches back to gamepad prompts as usual.
//   B (KeyboardMove): while gamepad prompts are shown, switch to keyboard prompts when a direction is pressed on the keyboard and the gamepad has no input.
//   C (part of FixFlicker): while keyboard prompts are shown, switch back to gamepad prompts when any pad control (including LB/RB and the D-pad) has input.
//      The game's UpdateInputType only looks at InControl's AnyButtonIsPressed (face buttons etc., not LB/RB) and the sticks, so in 0.2.0,
//      pressing only LB/RB after Fix A had kept keyboard prompts left the keyboard prompts on screen even though the pad worked.
//  Works with or without any translation mod.
using System;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using InControl;

namespace HighlandSongInputFix
{
    [BepInPlugin("a.highlandsong.inputfix", "HighlandSongInputFix", "0.2.1")]
    public class InputFixPlugin : BaseUnityPlugin
    {
        static InputFixPlugin I;
        static ConfigEntry<bool> FixFlicker, KeyboardMove, Log;
        static MethodInfo _setType;
        static FieldInfo _activeType;
        static int _logged;
        const int MaxLogLines = 50;

        void Awake()
        {
            I = this;
            FixFlicker = Config.Bind("InputFix", "FixFlicker", true,
                "While keyboard prompts are shown, do not switch back to the gamepad unless it has input (stops the flicker and the ignored keys)\n" +
                "キーボードを使っているとき、パッドに入力が無ければパッド表示に戻さない（表示のパタパタとキーが効かないのを止める）");
            KeyboardMove = Config.Bind("InputFix", "KeyboardMove", true,
                "Switch to keyboard prompts when you walk with the keyboard (arrow keys etc.)\n" +
                "キーボードで歩いたら（左右上下）キーボード表示にする");
            Log = Config.Bind("InputFix", "Log", true,
                "Write a log line when a fix takes effect (first " + MaxLogLines + " times only)\n" +
                "直しが働いたことをログに書く（最初の " + MaxLogLines + " 回だけ）");
            try
            {
                var h = new Harmony("a.highlandsong.inputfix");
                _setType = AccessTools.Method(typeof(GameInput), "SetActiveInputType");
                _activeType = AccessTools.Field(typeof(GameInput), "_activeInputType");
                if (_setType == null || _activeType == null) throw new MissingMemberException("GameInput.SetActiveInputType / _activeInputType");
                h.Patch(AccessTools.Method(typeof(GameInput), "OnActiveDeviceChanged"), prefix: new HarmonyMethod(typeof(InputFixPlugin), nameof(OnActiveDeviceChangedPrefix)));
                h.Patch(AccessTools.Method(typeof(GameInput), "UpdateInputType"), postfix: new HarmonyMethod(typeof(InputFixPlugin), nameof(UpdateInputTypePostfix)));
                Logger.LogInfo($"Loaded / 読み込み: FixFlicker {FixFlicker.Value}, KeyboardMove {KeyboardMove.Value}");
            }
            catch (Exception e) { Logger.LogError("Could not patch the game / 入れられない: " + e); }
        }

        static void Note(string s)
        {
            if (Log.Value && _logged < MaxLogLines) { _logged++; I.Logger.LogInfo(s); }
        }

        // パッドのどれかの操作（LB・RB・トリガー・十字キー・Start なども）にこのフレーム入力があるか。
        // InControl の AnyButtonIsPressed は Action1〜12・Button0〜19 だけを数え、LB・RB などが入らないので使わない（InControl/Utility.cs TargetIsButton）。
        // IsActive は InputDevice.Commit で、受け身でない操作のどれかに入力があるときだけ真になる（InControl/InputDevice.cs 755〜763 行）。
        // Whether any control of the pad (including LB/RB, triggers, D-pad, Start) has input this frame.
        // InControl's AnyButtonIsPressed only counts Action1-12 and Button0-19, not LB/RB, so it is not used here (InControl/Utility.cs TargetIsButton).
        // IsActive is set in InputDevice.Commit and is true only when some non-passive control has input (InControl/InputDevice.cs lines 755-763).
        static bool HasInput(InputDevice d)
        {
            return d != null && d.IsActive;
        }

        // 直し A / Fix A
        static bool OnActiveDeviceChangedPrefix(InputDevice device)
        {
            try
            {
                if (!FixFlicker.Value) return true;
                if (GameInput.activeInputType == GameInput.InputType.KeyboardAndMouse && device != null
                    && device.DeviceClass == InputDeviceClass.Controller && !HasInput(device))
                {
                    Note($"Fix A: gamepad [{device.Name}] became active without input; kept keyboard prompts (frame {UnityEngine.Time.frameCount})");
                    return false;
                }
            }
            catch (Exception e) { I.Logger.LogError("Fix A failed / 直し A で失敗: " + e.Message); }
            return true;
        }

        // 直し C / Fix C: キーボード表示のとき、パッドのどれかの操作に入力があればパッド表示に戻す。
        // 入力の状態は消さない（消すと、いま押した LB などがゲームに届かない: OneAxisInputControl.ClearInputState → 次の Commit で WasPressed が偽）。
        // While keyboard prompts are shown, switch back to gamepad prompts when any pad control has input, without clearing the input
        // (clearing would swallow the LB/RB press that was just made).
        static void SwitchBackToGamepad()
        {
            if (!FixFlicker.Value || GameInput.activeInputType != GameInput.InputType.KeyboardAndMouse) return;
            var d = InputManager.ActiveDevice;
            if (d == null || d.DeviceClass != InputDeviceClass.Controller || !HasInput(d)) return;
            Note($"Fix C: input on gamepad [{d.Name}]; switched back to gamepad prompts (frame {UnityEngine.Time.frameCount})");
            _activeType.SetValue(null, GameInput.InputType.Gamepad);
            GameInput.onInputTypeChanged?.Invoke(GameInput.InputType.Gamepad);
        }

        // 直し B / Fix B
        static void UpdateInputTypePostfix(GameInput __instance)
        {
            try { SwitchBackToGamepad(); }
            catch (Exception e) { I.Logger.LogError("Fix C failed / 直し C で失敗: " + e.Message); }
            try
            {
                if (!KeyboardMove.Value || GameInput.activeInputType != GameInput.InputType.Gamepad) return;
                if (HasInput(InputManager.ActiveDevice)) return;
                var m = __instance.mapping;
                foreach (var a in new[] { m.moveLeft, m.moveRight, m.moveUp, m.moveDown })
                {
                    if (a != null && a.State && __instance.GetStateEventIsFromKeyboard(a))
                    {
                        Note($"Fix B: walked with the keyboard ({a.Name}); switched to keyboard prompts (frame {UnityEngine.Time.frameCount})");
                        _setType.Invoke(null, new object[] { GameInput.InputType.KeyboardAndMouse, false });
                        return;
                    }
                }
            }
            catch (Exception e) { I.Logger.LogError("Fix B failed / 直し B で失敗: " + e.Message); }
        }
    }
}
