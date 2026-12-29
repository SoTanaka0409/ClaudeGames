using UnityEngine;
using UnityEngine.InputSystem;

namespace SkyCrossing.Player
{
    /// <summary>
    /// キーボードとマウスの入力をまとめて読む（試作用。ボタンの割り当ては後で設定画面にする）。
    /// WASD 移動 / マウス 視点 / Space ジャンプ・滑空 / Shift 回避（押し続けでダッシュ）
    /// 左クリック 通常の攻撃 / 右クリック 技1 / Q 技2 / E 話す / F2 試験飛行 / F3 FPS表示
    /// </summary>
    public sealed class PlayerInputReader : MonoBehaviour
    {
        private InputAction move;
        private InputAction look;
        private InputAction jump;
        private InputAction dodge;
        private InputAction attack;
        private InputAction ability;
        private InputAction skill2;
        private InputAction ultimate;
        private InputAction interact;
        private InputAction debugFly;
        private InputAction debugFps;

        /// <summary>
        /// 会話中などで操作を止めるとき true。全員で1つ（キャラごとに持つと、会話中に操作キャラが替わったとき、
        /// 古いキャラに止めが残って、そのキャラへ戻ると動けず・切り替えもできなくなる。2026-12-29 の試験で再現）。
        /// </summary>
        private static bool locked;

        public bool Locked { get => locked || (MenuBlock && !IsVirtual); set => locked = value; }

        /// <summary>会話などの「操作止め」だけ（画面が開いている分は含まない）。表示・試験用。</summary>
        public static bool DialogueLocked => locked;

        /// <summary>操作止めを全部外す（場面を替えるとき・試験の後始末）。</summary>
        public static void ResetLock() => locked = false;

        /// <summary>画面（タイトル・装備）が開いている間は、操作を受け付けない。</summary>
        public static bool MenuBlock { get; set; }

        /// <summary>
        /// 仲間のAIが動かしているとき true（キーボード・マウスを読まず、下の Virtual… の値を使う）。
        /// 3人の仲間は、それぞれ自分の入力を持つ。操作するキャラだけが本物の入力を読む（設計図 第9版 3-3）。
        /// </summary>
        public bool IsVirtual { get; set; }

        /// <summary>この時刻までは、攻撃・技・回避・ジャンプを受け付けない（切り替えた直後の入力の重なりを防ぐ）。</summary>
        public float BlockActionsUntil { get; set; }

        // AIが書きこむ値（1フレームだけ押す物は、読まれたら消える）
        public Vector2 VirtualMove;
        public bool VirtualDash;
        public bool VirtualAttackHeld;
        public Vector3? VirtualAim;
        private bool vJump, vDodge, vAttack, vAbility, vSkill2, vUltimate;
        public void PressUltimate() => vUltimate = true;
        public void PressJump() => vJump = true;
        public void PressDodge() => vDodge = true;
        public void PressAttack() => vAttack = true;
        public void PressAbility() => vAbility = true;
        public void PressSkill2() => vSkill2 = true;

        private bool Blocked => Locked || Time.time < BlockActionsUntil;
        private static bool Take(ref bool flag) { bool v = flag; flag = false; return v; }

        public Vector2 Move => IsVirtual ? VirtualMove : Locked ? Vector2.zero : move.ReadValue<Vector2>();
        /// <summary>マウスの矢印を出している間（Alt）は、視点を回さない。</summary>
        public static bool LookBlocked { get; set; }

        public Vector2 Look => IsVirtual || Locked || LookBlocked ? Vector2.zero : look.ReadValue<Vector2>();
        public bool JumpPressed => IsVirtual ? Take(ref vJump) : !Blocked && jump.WasPressedThisFrame();
        public bool JumpHeld => IsVirtual ? false : !Locked && jump.IsPressed();
        public bool DodgePressed => IsVirtual ? Take(ref vDodge) : !Blocked && dodge.WasPressedThisFrame();
        public bool DashHeld => IsVirtual ? VirtualDash : !Locked && dodge.IsPressed();
        public bool AttackPressed => IsVirtual ? Take(ref vAttack) : !Blocked && attack.WasPressedThisFrame();
        public bool AttackHeld => IsVirtual ? VirtualAttackHeld : !Blocked && attack.IsPressed();
        public bool AbilityPressed => IsVirtual ? Take(ref vAbility) : !Blocked && ability.WasPressedThisFrame();
        public bool UltimatePressed => IsVirtual ? Take(ref vUltimate) : !Blocked && ultimate.WasPressedThisFrame();
        public bool Skill2Pressed => IsVirtual ? Take(ref vSkill2) : !Blocked && skill2.WasPressedThisFrame();

        /// <summary>AIの入力を全部離す（AIから人へ、人からAIへ切り替えるとき）。</summary>
        public void ClearVirtual()
        {
            VirtualMove = Vector2.zero;
            VirtualDash = false;
            VirtualAttackHeld = false;
            VirtualAim = null;
            vJump = vDodge = vAttack = vAbility = vSkill2 = vUltimate = false;
        }

        /// <summary>話す・会話を進めるボタン（会話中も読む）。</summary>
        public bool InteractPressed => !IsVirtual && interact.WasPressedThisFrame();
        public bool DebugFlyPressed => !IsVirtual && debugFly.WasPressedThisFrame();
        public bool DebugFpsPressed => !IsVirtual && debugFps.WasPressedThisFrame();

        private void Awake()
        {
            move = new InputAction("Move", InputActionType.Value);
            move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w")
                .With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a")
                .With("Right", "<Keyboard>/d");
            move.AddBinding("<Gamepad>/leftStick");

            look = new InputAction("Look", InputActionType.Value);
            look.AddBinding("<Mouse>/delta");
            look.AddBinding("<Gamepad>/rightStick").WithProcessor("scaleVector2(x=12,y=12)");

            jump = Button("Jump", "<Keyboard>/space", "<Gamepad>/buttonSouth");
            dodge = Button("Dodge", "<Keyboard>/leftShift", "<Gamepad>/buttonEast");
            attack = Button("Attack", "<Mouse>/leftButton", "<Gamepad>/buttonWest");
            ability = Button("Ability", "<Mouse>/rightButton", "<Gamepad>/rightShoulder");
            skill2 = Button("Skill2", "<Keyboard>/q", "<Gamepad>/leftShoulder");
            ultimate = Button("Ultimate", "<Keyboard>/r", "<Gamepad>/rightTrigger");
            interact = Button("Interact", "<Keyboard>/e", "<Gamepad>/buttonNorth");
            debugFly = Button("DebugFly", "<Keyboard>/f2", null);
            debugFps = Button("DebugFps", "<Keyboard>/f3", null);
        }

        private static InputAction Button(string name, string key, string pad)
        {
            var action = new InputAction(name, InputActionType.Button);
            action.AddBinding(key);
            if (!string.IsNullOrEmpty(pad))
            {
                action.AddBinding(pad);
            }
            return action;
        }

        private InputAction[] All => new[] { move, look, jump, dodge, attack, ability, skill2, ultimate, interact, debugFly, debugFps };

        private void OnEnable()
        {
            foreach (var action in All)
            {
                action.Enable();
            }
        }

        private void OnDisable()
        {
            foreach (var action in All)
            {
                action.Disable();
            }
        }

        private void OnDestroy()
        {
            foreach (var action in All)
            {
                action.Dispose();
            }
        }
    }
}
