using System;
using System.Collections.Generic;
using SkyCrossing.Core;
using SkyCrossing.Player;
using SkyCrossing.World;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SkyCrossing.Party
{
    /// <summary>
    /// 3人の仲間をまとめる役。操作するキャラの切り替え（Tab＝次、1・2・3＝直接、顔のクリック）、
    /// 倒れた仲間の起き上がり、全員が倒れたときの再開を受け持つ（設計図 第9版 3-3）。
    /// </summary>
    public sealed class PartyManager : MonoBehaviour
    {
        [SerializeField] private List<PartyMember> members = new List<PartyMember>();
        [SerializeField] private OrbitCamera orbitCamera;
        [SerializeField] private UI.PrototypeHud hud;
        [SerializeField] private Dialogue.DialogueRunner dialogue;
        [SerializeField, Min(0f)] private float switchInvulnerable = 0.5f;
        [SerializeField, Min(0f)] private float switchInputBlock = 0.3f;
        [SerializeField, Min(1f)] private float autoReviveSeconds = 15f;

        private InputAction next;
        private readonly InputAction[] direct = new InputAction[3];
        private readonly Dictionary<PartyMember, float> downSince = new Dictionary<PartyMember, float>();
        private float controlledDownSince = -1f;

        public static PartyManager Instance { get; private set; }
        public IReadOnlyList<PartyMember> Members => members;
        public int ControlledIndex { get; private set; }
        public PartyMember Controlled => ControlledIndex >= 0 && ControlledIndex < members.Count ? members[ControlledIndex] : null;

        /// <summary>切り替えたとき（新しく操作するキャラ）。</summary>
        public event Action<PartyMember> Switched;

        public void Configure(List<PartyMember> newMembers, OrbitCamera cam, UI.PrototypeHud newHud, Dialogue.DialogueRunner newDialogue)
        {
            members = newMembers;
            orbitCamera = cam;
            hud = newHud;
            dialogue = newDialogue;
        }

        private void Awake()
        {
            Instance = this;
            next = new InputAction("NextMember", InputActionType.Button, "<Keyboard>/tab");
            next.AddBinding("<Gamepad>/dpad/right");
            string[] keys = { "<Keyboard>/1", "<Keyboard>/2", "<Keyboard>/3" };
            for (int i = 0; i < 3; i++)
            {
                direct[i] = new InputAction("Member" + (i + 1), InputActionType.Button, keys[i]);
            }
            // 最初は主人公（0番）を操作し、残りはAI
            for (int i = 0; i < members.Count; i++)
            {
                if (members[i] != null && members[i].Input != null)
                {
                    members[i].Input.IsVirtual = i != 0;
                }
            }
            ControlledIndex = 0;
            if (Controlled != null)
            {
                PlayerController.Controlled = Controlled.Controller;
            }
        }

        private void Start()
        {
            PartyRules.Validate(members);
            if (RespawnService.Instance != null)
            {
                RespawnService.Instance.Respawned += OnRespawned;
            }
        }

        private void OnEnable()
        {
            PlayerController.WindLanded += OnWindLanded;
            next.Enable();
            foreach (InputAction a in direct) a.Enable();
        }

        private void OnDisable()
        {
            PlayerController.WindLanded -= OnWindLanded;
            next.Disable();
            foreach (InputAction a in direct) a.Disable();
        }

        private void OnDestroy()
        {
            next.Dispose();
            foreach (InputAction a in direct) a.Dispose();
            if (Instance == this)
            {
                Instance = null;
                PlayerController.Controlled = null;
            }
            if (RespawnService.Instance != null)
            {
                RespawnService.Instance.Respawned -= OnRespawned;
            }
        }

        private bool InputLocked => Controlled != null && Controlled.Input != null && Controlled.Input.Locked;

        private void Update()
        {
            if (InputLocked)
            {
                // 押されたのに切り替えられないときは、理由を出す
                if (!UI.MenuState.Open && Time.time >= nextBlockedToastAt && AnySwitchKeyPressed())
                {
                    nextBlockedToastAt = Time.time + 1f;
                    hud?.Toast("会話中は切り替えられません");
                }
            }
            else
            {
                if (next.WasPressedThisFrame())
                {
                    SwitchToNextAlive();
                }
                for (int i = 0; i < direct.Length; i++)
                {
                    if (direct[i].WasPressedThisFrame())
                    {
                        if (!SwitchTo(i) && i != ControlledIndex && i < members.Count && members[i] != null && members[i].Health != null && members[i].Health.IsDead)
                        {
                            hud?.Toast($"{members[i].DisplayName}は倒れているので切り替えられません");
                        }
                    }
                }
            }
            UpdateDowned();
        }

        private float nextBlockedToastAt;

        private bool AnySwitchKeyPressed()
        {
            if (next.WasPressedThisFrame()) return true;
            foreach (InputAction a in direct)
            {
                if (a.WasPressedThisFrame()) return true;
            }
            return false;
        }

        /// <summary>次の、倒れていない仲間へ切り替える。</summary>
        public bool SwitchToNextAlive()
        {
            for (int step = 1; step < members.Count; step++)
            {
                int i = (ControlledIndex + step) % members.Count;
                if (SwitchTo(i))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>操作するキャラを替える。倒れている仲間・今のキャラには替えない。</summary>
        public bool SwitchTo(int index)
        {
            if (index < 0 || index >= members.Count || index == ControlledIndex)
            {
                return false;
            }
            PartyMember to = members[index];
            if (to == null || to.Health == null || to.Health.IsDead)
            {
                return false;
            }
            PartyMember from = Controlled;
            if (from != null && from.Input != null)
            {
                // それまで操作していたキャラは、すぐAIに渡す（押していた入力は全部離す）
                from.Input.ClearVirtual();
                from.Input.IsVirtual = true;
            }
            to.Input.ClearVirtual();
            to.Input.IsVirtual = false;
            to.Input.BlockActionsUntil = Time.time + switchInputBlock;
            to.Health.SetInvulnerable(switchInvulnerable);
            ControlledIndex = index;
            PlayerController.Controlled = to.Controller;
            if (orbitCamera != null)
            {
                orbitCamera.Retarget(to.transform, to.Input, 0.4f);
            }
            if (hud != null)
            {
                hud.Configure(to.Controller, to.Combat, to.Health);
            }
            if (dialogue != null)
            {
                dialogue.Configure(to.Input);
            }
            if (RespawnService.Instance != null)
            {
                RespawnService.Instance.SetPlayer(to.Controller);
            }
            controlledDownSince = -1f;
            to.Combat?.PlayVoiceLine(SkyCrossing.Data.VoiceScene.Switch);
            Switched?.Invoke(to);
            return true;
        }

        /// <summary>
        /// 倒れた仲間：AIの仲間は 15秒で起き上がる（ヒーラーが起こせば、すぐ）。
        /// 操作中のキャラが倒れたら、1.2秒後に、倒れていない仲間へ自動で切り替える。全員が倒れたら、再開の灯台から（RespawnService）。
        /// </summary>
        private void UpdateDowned()
        {
            foreach (PartyMember m in members)
            {
                if (m == null || m.Health == null)
                {
                    continue;
                }
                if (m == Controlled)
                {
                    continue;
                }
                if (m.Health.IsDead)
                {
                    if (!downSince.ContainsKey(m))
                    {
                        downSince[m] = Time.time;
                    }
                    else if (Time.time - downSince[m] >= autoReviveSeconds)
                    {
                        ReviveMember(m, 0.4f);
                    }
                }
                else
                {
                    downSince.Remove(m);
                }
            }

            PartyMember c = Controlled;
            if (c != null && c.Health != null && c.Health.IsDead)
            {
                if (controlledDownSince < 0f)
                {
                    controlledDownSince = Time.time;
                }
                else if (Time.time - controlledDownSince >= 1.2f && !(dialogue != null && dialogue.IsOpen) && !UI.MenuState.Open)
                {   // 会話中・画面が開いている間は、閉じてから切り替える
                    if (SwitchToNextAlive())
                    {
                        downSince[c] = Time.time;
                    }
                }
            }
            else
            {
                controlledDownSince = -1f;
            }
        }

        private void OnWindLanded(PlayerController who, Vector3 point)
        {
            if (who == PlayerController.Controlled)
            {
                GatherAt(point);
            }
        }

        /// <summary>操作していない仲間を、その場所のまわり（左右3m）へ同時に移す。倒れている仲間は動かさない。</summary>
        public void GatherAt(Vector3 point)
        {
            PartyMember c = Controlled;
            if (c == null)
            {
                return;
            }
            int slot = 0;
            Vector3 right = c.transform.right;
            right.y = 0f;
            right = right.sqrMagnitude > 0.01f ? right.normalized : Vector3.right;
            foreach (PartyMember m in members)
            {
                if (m == null || m == c || m.Health == null || m.Health.IsDead)
                {
                    continue;
                }
                slot++;
                Vector3 p = point + right * (slot % 2 == 1 ? 3f : -3f) - c.transform.forward * 1.5f;
                m.Controller.Teleport(CompanionBrain.GroundPoint(p, point.y), c.transform.rotation);
                m.Input.ClearVirtual();
            }
        }

        /// <summary>倒れた仲間を起こす。</summary>
        public static void ReviveMember(PartyMember m, float ratio)
        {
            if (m == null || m.Health == null || !m.Health.IsDead)
            {
                return;
            }
            m.Health.Revive(ratio);
            m.Health.SetInvulnerable(1.5f);
            m.Controller.Revive();
            Combat.SkillVfx.Ring(m.transform.position, 1.5f, new Color(0.5f, 1f, 0.55f), 0.6f);
        }

        /// <summary>再開したとき：仲間も全員起こして、灯台のそばへ。</summary>
        private void OnRespawned(bool fromFall)
        {
            PartyMember c = Controlled;
            if (c == null)
            {
                return;
            }
            int slot = 0;
            foreach (PartyMember m in members)
            {
                if (m == null || m == c)
                {
                    continue;
                }
                slot++;
                if (m.Health.IsDead)
                {
                    m.Health.Revive(1f);
                    m.Controller.Revive();
                }
                m.Health.RestoreFull();
                Vector3 p = c.transform.position - c.transform.forward * 2f + c.transform.right * (slot == 1 ? 1.8f : -1.8f);
                m.Controller.Teleport(CompanionBrain.GroundPoint(p, c.transform.position.y), c.transform.rotation);
            }
        }
    }
}
