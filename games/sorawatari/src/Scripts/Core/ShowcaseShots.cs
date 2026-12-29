using System;
using System.Collections;
using System.IO;
using SkyCrossing.Player;
using SkyCrossing.Combat;
using SkyCrossing.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SkyCrossing.Core
{
    /// <summary>
    /// 見た目の確認用：起動のときに「-showcaseShot フォルダ」を付けると、主人公を大きく写す画像と、景色の画像を決まった位置から撮って、終わる。
    /// 付けなければ何もしない（遊ぶときには動かない）。前と後で同じ位置から撮れるよう、位置は場面の中の物から決める。
    /// </summary>
    public sealed class ShowcaseShots : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Init()
        {
            if (Application.isEditor || string.IsNullOrEmpty(Arg("-showcaseShot")))
            {
                return;
            }
            var go = new GameObject("ShowcaseShots");
            DontDestroyOnLoad(go);
            go.AddComponent<ShowcaseShots>();
        }

        private static string Arg(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase)) return args[i + 1];
            }
            return null;
        }

        private IEnumerator Start()
        {
            string folder = Arg("-showcaseShot");
            string wantScene = Arg("-scene");
            float wait = 0f;
            while (!string.IsNullOrEmpty(wantScene) && SceneManager.GetActiveScene().name != wantScene && wait < 20f)
            {
                wait += Time.unscaledDeltaTime;
                yield return null;
            }
            for (int i = 0; i < 90; i++) yield return null;

            Directory.CreateDirectory(folder);
            var player = PlayerController.Main;
            Camera cam = Camera.main;
            var orbit = FindFirstObjectByType<OrbitCamera>();
            if (orbit != null) orbit.enabled = false;
            var hud = FindFirstObjectByType<PrototypeHud>();
            if (hud != null) hud.enabled = false;
            if (player == null || cam == null)
            {
                Application.Quit(2);
                yield break;
            }

            // 主人公を「日の光を斜め前から受ける向き」にする（前と後で同じ）
            Vector3 sun = RenderSettings.sun != null ? RenderSettings.sun.transform.forward : new Vector3(-0.5f, -0.6f, 0.6f);
            Vector3 face = Vector3.ProjectOnPlane(-sun, Vector3.up).normalized;
            face = Quaternion.Euler(0f, 30f, 0f) * face;
            Transform p = player.transform;
            Vector3 right = Vector3.Cross(Vector3.up, face).normalized;
            GameObject girl = GameObject.Find("Hero_Beast_Girl_Sample_Standing");

            void Pose()
            {
                p.rotation = Quaternion.LookRotation(face);
                if (girl != null)
                {
                    Vector3 gp = p.position + right * 1.4f;
                    gp.y = p.position.y + 0.05f;
                    if (Physics.Raycast(gp + Vector3.up * 5f, Vector3.down, out RaycastHit hit, 20f, ~0, QueryTriggerInteraction.Ignore))
                    {
                        gp.y = hit.point.y;
                    }
                    girl.transform.position = gp;
                    girl.transform.rotation = Quaternion.LookRotation(face);
                }
            }

            IEnumerator Shot(string name, Vector3 camPos, Vector3 lookAt, float fov)
            {
                Pose();
                cam.fieldOfView = fov;
                cam.transform.position = camPos;
                cam.transform.rotation = Quaternion.LookRotation(lookAt - camPos);
                for (int i = 0; i < 20; i++)
                {
                    Pose();
                    yield return null;
                }
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, name + ".png"));
                yield return null;
                yield return null;
            }

            // 仲間が新しい向きの後ろに落ち着くまで待つ（主人公の向きを変えた直後は、仲間がまだ歩いている途中）
            for (int i = 0; i < 360; i++)
            {
                Pose();
                yield return null;
            }
            Vector3 pos = p.position;
            Vector3 chest = pos + Vector3.up * 1.25f;
            // 1. 主人公の正面・大きく（胸から上が画面の半分くらい）
            yield return Shot("hero_close", chest + face * 2.1f + right * 0.35f + Vector3.up * 0.15f, chest + Vector3.up * 0.1f, 38f);
            // 2. 主人公の斜め前・全身（男女が並ぶ）
            yield return Shot("hero_full", pos + Vector3.up * 1.3f + (face * 0.85f + right * 0.5f).normalized * 4.6f, pos + Vector3.up * 1.0f + right * 0.7f, 45f);
            // 3. 主人公と景色（村の広場から森の方）
            yield return Shot("hero_scene", pos + Vector3.up * 2.4f + face * 6.5f - right * 2.5f, pos + Vector3.up * 1.4f - face * 6f, 55f);

            // 3b. 動きの姿（走る・剣・滑空）。動きを決まった瞬間で止めて、斜め前から全身を写す
            Animator animator = p.GetComponentInChildren<Animator>();
            if (animator != null)
            {
                var driver = p.GetComponent<PlayerAnimationDriver>();
                if (driver != null) driver.enabled = false;
                var charAnim = p.GetComponent<CharacterAnimator>();
                if (charAnim != null) charAnim.enabled = false;
                (string state, float t, string file)[] poses =
                {
                    ("Sprint_Loop", 0.3f, "pose_run"), ("Sword_Regular_A", 0.45f, "pose_sword"), ("Hero_Glide_Loop", 0.15f, "pose_glide"), ("Pray", 0.62f, "pose_pray"), ("Revive_Ally", 0.55f, "pose_revive"),
                    ("Sword_Combo_A_v2", 0.3f, "act_sword_a"), ("Sword_Combo_B_v2", 0.3f, "act_sword_b"), ("Sword_Combo_C_v2", 0.4f, "act_sword_c"),
                    ("Dodge_Roll", 0.2f, "act_dodge_roll_1start"), ("Dodge_Roll", 0.5f, "act_dodge_roll_2middle"), ("Dodge_Roll", 0.85f, "act_dodge_roll_3end"), ("Dodge_Step_F", 0.5f, "act_dodge_step"), ("Hit_React_Light", 0.2f, "act_hit_react"),
                };
                foreach (var pose in poses)
                {
                    animator.speed = 1f;
                    animator.Play(pose.state, 0, pose.t);
                    animator.Update(0f);
                    animator.speed = 0f;
                    yield return Shot(pose.file, pos + Vector3.up * 1.2f + (face * 0.8f + right * 0.6f).normalized * 3.6f, pos + Vector3.up * 1.0f, 45f);
                }
                animator.speed = 1f;
                if (driver != null) driver.enabled = true;
                if (charAnim != null) charAnim.enabled = true;
            }

            // 3c. 盾使い・弓使い（2026-12-28）：持ち物と構えを、前・後ろ・横から写す。仲間の魔法使い（女の子 v3）も
            var applier = p.GetComponent<SkyCrossing.Party.BuildApplier>();
            if (applier != null && animator != null)
            {
                var driver2 = p.GetComponent<PlayerAnimationDriver>();
                var charAnim2 = p.GetComponent<CharacterAnimator>();
                (string job, string state, float t, string tag)[] jobs =
                {
                    ("shieldbearer", "Shield_Guard_Loop", 0.3f, "shield_guard"), ("shieldbearer", "Shield_Bash", 0.35f, "shield_bash"),
                    ("archer", "Idle_Loop", 0.3f, "archer_idle"), ("archer", "Player_Bow_Shoot", 0.5f, "archer_shoot"),
                };
                foreach (var j in jobs)
                {
                    applier.ChangeJob(j.job);
                    yield return null;
                    yield return null;
                    if (driver2 != null) driver2.enabled = false;
                    if (charAnim2 != null) charAnim2.enabled = false;
                    animator.speed = 1f;
                    animator.Play(j.state, 0, j.t);
                    animator.Update(0f);
                    animator.speed = 0f;
                    yield return Shot("job_" + j.tag + "_front", pos + Vector3.up * 1.2f + (face * 0.8f + right * 0.6f).normalized * 3.4f, pos + Vector3.up * 1.0f, 45f);
                    yield return Shot("job_" + j.tag + "_back", pos + Vector3.up * 1.4f + (-face * 0.8f + right * 0.5f).normalized * 3.4f, pos + Vector3.up * 1.0f, 45f);
                    yield return Shot("job_" + j.tag + "_side", pos + Vector3.up * 1.2f + right * 3.2f, pos + Vector3.up * 1.0f, 45f);
                    animator.speed = 1f;
                    if (driver2 != null) driver2.enabled = true;
                    if (charAnim2 != null) charAnim2.enabled = true;
                }
                applier.ChangeJob("swordsman");
                GameObject mageObj = GameObject.Find("Companion_mage");
                if (mageObj != null)
                {
                    Vector3 mp = mageObj.transform.position;
                    mageObj.transform.rotation = Quaternion.LookRotation(face);
                    Vector3 mchest = mp + Vector3.up * 1.25f;
                    yield return Shot("girl_v3_close", mchest + face * 2.1f + right * 0.35f + Vector3.up * 0.15f, mchest + Vector3.up * 0.1f, 38f);
                    yield return Shot("girl_v3_full", mp + Vector3.up * 1.2f + (face * 0.8f + right * 0.6f).normalized * 3.4f, mp + Vector3.up * 1.0f, 45f);
                    yield return Shot("girl_v3_back", mp + Vector3.up * 1.4f + (-face * 0.8f + right * 0.5f).normalized * 3.4f, mp + Vector3.up * 1.0f, 45f);
                }
            }

            // 4. 岩の近く：村にいちばん近い岩を写す
            GameObject rocks = GameObject.Find("World/Rocks");
            if (rocks != null && rocks.transform.childCount > 0)
            {
                Transform best = rocks.transform.GetChild(0);
                foreach (Transform r in rocks.transform)
                {
                    if ((r.position - pos).sqrMagnitude < (best.position - pos).sqrMagnitude) best = r;
                }
                Vector3 toward = Vector3.ProjectOnPlane(best.position - pos, Vector3.up).normalized;
                Vector3 camPos = best.position - toward * 9f + Vector3.up * 3f;
                if (Physics.Raycast(camPos + Vector3.up * 50f, Vector3.down, out RaycastHit h, 200f, ~0, QueryTriggerInteraction.Ignore))
                {
                    camPos.y = Mathf.Max(camPos.y, h.point.y + 1.8f);
                }
                yield return Shot("rock_near", camPos, best.position + Vector3.up * 0.8f, 55f);
            }

            // 5. 森の中：木を近くから
            var terrain = Terrain.activeTerrain;
            if (terrain != null)
            {
                Vector3 forest = new Vector3(-20f, 0f, 200f);
                forest.y = terrain.SampleHeight(forest) + terrain.transform.position.y + 2.2f;
                Vector3 look = new Vector3(-20f, 0f, 240f);
                look.y = terrain.SampleHeight(look) + terrain.transform.position.y + 5f;
                yield return Shot("forest_near", forest, look, 60f);
            }

            // 迷わない工夫（A-3）：コンパスの帯・今の目的・光の道案内（G）。目的地の方を向いて、少し後ろから写す
            var trail = FindFirstObjectByType<GuideTrail>();
            if (trail != null && SkyCrossing.World.NavTargets.TryGetObjective(pos, out SkyCrossing.World.NavMarker goal))
            {
                if (hud != null) hud.enabled = true;
                Vector3 toGoal = Vector3.ProjectOnPlane(goal.Position - pos, Vector3.up).normalized;
                p.rotation = Quaternion.LookRotation(toGoal);
                trail.Show();
                cam.fieldOfView = 60f;
                cam.transform.position = pos - toGoal * 5f + Vector3.up * 3.2f;
                cam.transform.rotation = Quaternion.LookRotation(toGoal * 12f + Vector3.down * 1.2f);
                for (int i = 0; i < 40; i++) yield return null;
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, "guide_trail.png"));
                yield return null;
                yield return null;
                trail.Hide();
                if (hud != null) hud.enabled = false;
            }

            // 陣地（G2）と嵐の島（G3）
            foreach (var spot in new[] { ("Camp_East", "camp.png", new Vector3(-14f, 7f, -22f), 1.5f), ("StormIsland", "storm_island.png", new Vector3(-8f, 8f, -28f), 2.5f) })
            {
                GameObject target = GameObject.Find(spot.Item1);
                if (target == null) continue;
                Vector3 c = target.transform.position;
                if (hud != null) hud.enabled = false;
                cam.fieldOfView = 65f;
                cam.transform.position = c + spot.Item3;
                cam.transform.rotation = Quaternion.LookRotation((c + Vector3.up * spot.Item4) - cam.transform.position);
                for (int i = 0; i < 40; i++) yield return null;
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, spot.Item2));
                yield return null;
                yield return null;
            }

            // 空賊の頭・嵐の島（下から見た姿）・遠景の島・陣地の別角度・目的地の目印
            GameObject bossObj = GameObject.Find("SkyPirateBoss");
            if (bossObj != null)
            {
                if (hud != null) hud.enabled = false;
                Vector3 bp = bossObj.transform.position;
                Vector3 bf = bossObj.transform.forward;
                cam.fieldOfView = 45f;
                cam.transform.position = bp + bf * 6f + Vector3.up * 2.2f + bossObj.transform.right * 1.5f;
                cam.transform.rotation = Quaternion.LookRotation((bp + Vector3.up * 1.9f) - cam.transform.position);
                for (int i = 0; i < 40; i++) yield return null;
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, "boss_front.png"));
                yield return null;
                yield return null;
                cam.transform.position = bp - bf * 6f + Vector3.up * 2.4f - bossObj.transform.right * 2f;
                cam.transform.rotation = Quaternion.LookRotation((bp + Vector3.up * 1.9f) - cam.transform.position);
                for (int i = 0; i < 20; i++) yield return null;
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, "boss_back.png"));
                yield return null;
                yield return null;
            }
            GameObject stormObj = GameObject.Find("StormIsland");
            GameObject campObj = GameObject.Find("Camp_East");
            if (stormObj != null && campObj != null)
            {
                if (hud != null) hud.enabled = false;
                Vector3 sc = stormObj.transform.position;
                cam.fieldOfView = 60f;
                cam.transform.position = campObj.transform.position + new Vector3(-30f, 4f, -45f);
                cam.transform.rotation = Quaternion.LookRotation((sc - new Vector3(0f, 12f, 0f)) - cam.transform.position);
                for (int i = 0; i < 40; i++) yield return null;
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, "storm_from_below.png"));
                yield return null;
                yield return null;
                cam.transform.position = campObj.transform.position + new Vector3(16f, 6f, 20f);
                cam.transform.rotation = Quaternion.LookRotation((campObj.transform.position + new Vector3(0f, 1.5f, 4f)) - cam.transform.position);
                for (int i = 0; i < 30; i++) yield return null;
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, "camp_back.png"));
                yield return null;
                yield return null;
            }
            GameObject far1 = GameObject.Find("FarIsland_1_v2");
            if (far1 != null)
            {
                if (hud != null) hud.enabled = false;
                cam.fieldOfView = 40f;
                cam.transform.position = pos + Vector3.up * 220f;
                cam.transform.rotation = Quaternion.LookRotation(far1.transform.position + Vector3.up * 60f - cam.transform.position);
                for (int i = 0; i < 40; i++) yield return null;
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, "far_island.png"));
                yield return null;
                yield return null;
            }
            var beacon = FindFirstObjectByType<SkyCrossing.UI.ObjectiveBeacon>();
            if (beacon != null && SkyCrossing.World.NavTargets.TryGetObjective(pos, out SkyCrossing.World.NavMarker bg))
            {
                if (hud != null) hud.enabled = true;
                Vector3 to = Vector3.ProjectOnPlane(bg.Position - pos, Vector3.up).normalized;
                p.rotation = Quaternion.LookRotation(to);
                cam.fieldOfView = 60f;
                cam.transform.position = pos - to * 4f + Vector3.up * 3f;
                cam.transform.rotation = Quaternion.LookRotation(to * 20f + Vector3.up * 2f);
                for (int i = 0; i < 30; i++) yield return null;
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, "beacon.png"));
                yield return null;
                yield return null;
                if (hud != null) hud.enabled = false;
            }

            // 飛び道具の見た目（C）：風の刃・矢・敵の矢を、横切らせて撮る
            if (GameObject.Find("Town") != null)
            {
                Vector3 b = GameObject.Find("Town").transform.position + new Vector3(0f, 0f, -14f);
                if (hud != null) hud.enabled = false;
                cam.fieldOfView = 50f;
                cam.transform.position = b + new Vector3(0f, 2.2f, -6f);
                cam.transform.rotation = Quaternion.LookRotation((b + new Vector3(0f, 2f, 0f)) - cam.transform.position);
                Projectile.Spawn(b + new Vector3(-7f, 2.8f, 0f), Vector3.right, Team.Player, 0f, 9f, 0.4f, 3f, false, new Color(0.6f, 1f, 0.95f), new Vector3(0.5f, 0.3f, 1.4f));
                Projectile.Spawn(b + new Vector3(-7f, 2.0f, 0f), Vector3.right, Team.Player, 0f, 20f, 0.1f, 3f, false, new Color(1f, 0.95f, 0.6f), new Vector3(0.1f, 0.1f, 0.9f));
                Projectile.Spawn(b + new Vector3(-7f, 1.2f, 0f), Vector3.right, Team.Enemy, 0f, 16f, 0.1f, 3f, false, new Color(1f, 0.5f, 0.4f), new Vector3(0.1f, 0.1f, 0.9f));
                for (int i = 0; i < 28; i++) yield return null;
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, "projectiles.png"));
                yield return null;
                yield return null;
            }

            // 町（G1）：町の人と地図。
            GameObject townObj = GameObject.Find("Town");
            if (townObj != null)
            {
                if (hud != null) hud.enabled = true;
                Vector3 tc = townObj.transform.position;
                p.position = tc + new Vector3(0f, 1f, -4f);
                cam.fieldOfView = 65f;
                cam.transform.position = tc + new Vector3(-10f, 8f, -30f);
                cam.transform.rotation = Quaternion.LookRotation((tc + Vector3.up * 3f) - cam.transform.position);
                for (int i = 0; i < 40; i++) yield return null;
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, "town.png"));
                yield return null;
                yield return null;
                cam.transform.position = tc + new Vector3(0f, 14f, 38f);
                cam.transform.rotation = Quaternion.LookRotation((tc + new Vector3(0f, 2f, -4f)) - cam.transform.position);
                for (int i = 0; i < 20; i++) yield return null;
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, "town_wide.png"));
                yield return null;
                yield return null;
                cam.transform.position = tc + new Vector3(4f, 2.2f, 14f);
                cam.transform.rotation = Quaternion.LookRotation((tc + new Vector3(2f, 1.4f, 5f)) - cam.transform.position);
                for (int i = 0; i < 20; i++) yield return null;
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, "town_folk.png"));
                yield return null;
                yield return null;
                if (hud != null) hud.enabled = false;
            }

            // 画面（P4）：タイトルと装備。保存はしない（タイトルを「はじめる」で閉じない）
            IEnumerator Capture(string name)
            {
                for (int i = 0; i < 20; i++) yield return null;
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, name + ".png"));
                yield return null;
                yield return null;
            }
            if (hud != null) hud.enabled = true;
            if (orbit != null) orbit.enabled = true;
            var title = SkyCrossing.UI.TitleScreen.Instance;
            if (title != null)
            {
                title.Open();
                yield return Capture("ui_title");
                title.ShowNewGamePanel();
                yield return Capture("ui_title_new");
                title.ShowSettingsPanel();
                yield return Capture("ui_title_settings");
                title.Close();
            }
            var dmgNums = UnityEngine.Object.FindAnyObjectByType<SkyCrossing.UI.DamageNumbers>();
            if (dmgNums != null && Camera.main != null)
            {
                Camera mc = Camera.main;
                Vector3 c = mc.transform.position + mc.transform.forward * 7f;
                if (orbit != null) orbit.enabled = false;
                bool shownOk = dmgNums.Show(SkyCrossing.UI.DamageNumbers.Kind.Normal, 24f, c + mc.transform.right * -2.2f, null);

                dmgNums.Show(SkyCrossing.UI.DamageNumbers.Kind.Crit, 63f, c, null);
                dmgNums.Show(SkyCrossing.UI.DamageNumbers.Kind.Heal, 18f, c + mc.transform.right * 2.2f, null);
                dmgNums.Show(SkyCrossing.UI.DamageNumbers.Kind.Taken, 12f, c + mc.transform.right * 4.2f, null);
                yield return new WaitForEndOfFrame();   // 同じフレームで撮る（数字は一瞬で消えるため）
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, "dmg_numbers.png"));
                yield return null;
                yield return null;
            }
            var edgePlayer = SkyCrossing.Player.PlayerController.Main;
            if (edgePlayer != null)
            {
                Vector2 north = new Vector2(0f, 1f);
                float er = SkyCrossing.World.IslandBoundary.SoftRadius(north) + 45f;
                edgePlayer.Teleport(new Vector3(0f, 120f, er), Quaternion.identity);
                for (int i = 0; i < 40; i++)
                {
                    edgePlayer.transform.position = new Vector3(0f, 120f, er);   // 風に押されても、同じ所で撮る
                    yield return null;
                }
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, "edge_wind.png"));
                yield return null;
                yield return null;
                edgePlayer.Teleport(new Vector3(0f, 58f, -288f), Quaternion.identity);
            }
            var pauseScreen = SkyCrossing.UI.PauseScreen.Instance;
            if (pauseScreen != null)
            {
                pauseScreen.Open();
                for (int i = 0; i < 30; i++) yield return null;
                yield return Capture("ui_pause_controls");
                pauseScreen.ShowPage("volume");
                yield return Capture("ui_pause_volume");
                pauseScreen.ShowPage("screen");
                yield return Capture("ui_pause_screen");
                pauseScreen.Close();
            }
            var equip = SkyCrossing.UI.EquipmentScreen.Instance;
            if (equip != null)
            {
                equip.Open();
                equip.SelectTab(SkyCrossing.UI.EquipmentScreen.Tab.Weapon);
                if (equip.ListButtons.Count > 1)
                {
                    equip.ListButtons[1].GetComponent<SkyCrossing.UI.UiPointerRelay>()?.Enter?.Invoke();   // マウスを乗せたときの「今→後」
                }
                yield return Capture("ui_equip_weapon");
                equip.SelectSkillSlot(0);
                yield return Capture("ui_equip_skill");
                if (SkyCrossing.Party.PartyManager.Instance != null && SkyCrossing.Party.PartyManager.Instance.Members.Count > 2)
                {
                    equip.View(SkyCrossing.Party.PartyManager.Instance.Members[2]);
                    equip.SelectTab(SkyCrossing.UI.EquipmentScreen.Tab.Job);
                    yield return Capture("ui_equip_job_healer");
                }
                equip.Close();
            }

            // ---- 設計案14（S1〜S7）の確認画像 ----
            GameObject stormModel = GameObject.Find("StormIslandModel");
            if (stormModel != null)
            {
                if (hud != null) hud.enabled = false;
                if (orbit != null) orbit.enabled = false;
                Vector3 sc = stormModel.transform.position;
                Vector3 toTown = new Vector3(-0.35f, 0f, -0.94f).normalized;   // 町・陣地の側（南西）から見上げる
                foreach (float dist in new[] { 200f, 350f, 800f })
                {
                    cam.fieldOfView = 60f;
                    cam.transform.position = sc + toTown * dist + Vector3.down * Mathf.Min(40f, dist * 0.15f);
                    cam.transform.rotation = Quaternion.LookRotation(sc - cam.transform.position);
                    for (int i = 0; i < 60; i++) yield return null;   // 距離の切り替え（0.4秒おき）が働くのを待つ
                    yield return new WaitForEndOfFrame();
                    ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"storm_far_{dist:0}m.png"));
                    yield return null;
                    yield return null;
                }
            }
            if (hud != null) hud.enabled = true;
            if (orbit != null) orbit.enabled = true;
            var board = SkyCrossing.World.ObjectiveBoard.Instance;
            if (board != null)
            {
                for (int i = 0; i < 12 && !board.IsLast; i++)
                {
                    board.Advance();
                    var dlg = SkyCrossing.Dialogue.DialogueRunner.Instance;
                    for (int k = 0; k < 8 && dlg != null && dlg.IsOpen; k++) dlg.Advance();
                }
                for (int i = 0; i < 60; i++) yield return null;
                yield return Capture("objective_line_last_step");
            }
            var partyMgr = SkyCrossing.Party.PartyManager.Instance;
            if (partyMgr != null)
            {
                partyMgr.SwitchTo(1);
                for (int i = 0; i < 40; i++) yield return null;
                yield return Capture("party_switch_tab");
                partyMgr.SwitchTo(0);
                for (int i = 0; i < 30; i++) yield return null;
            }

            IEnumerator CamShot(Vector3 camPos, Vector3 lookAt, string shotName, int waitFrames)
            {
                if (orbit != null) orbit.enabled = false;
                cam.fieldOfView = 60f;
                cam.transform.position = camPos;
                cam.transform.rotation = Quaternion.LookRotation(lookAt - camPos);
                for (int i = 0; i < waitFrames; i++) yield return null;
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, shotName + ".png"));
                yield return null;
                yield return null;
            }

            // ---- 設計案14 S5・S6：上昇気流・中ボス・見回り ----
            if (hud != null) hud.enabled = false;
            GameObject ud1 = GameObject.Find("Updraft_1_Town");
            if (ud1 != null)
            {
                Vector3 u = ud1.transform.position;
                yield return CamShot(u + new Vector3(-12f, 6f, -14f), u + Vector3.up * 8f, "updraft_town_near", 60);
                yield return CamShot(u + new Vector3(-0.35f, 0.05f, -0.94f).normalized * 300f + Vector3.up * 10f, u + Vector3.up * 30f, "updraft_far_300m", 60);
                yield return CamShot(u + new Vector3(10f, 48f, -10f), u + Vector3.up * 36f, "updraft_top_view", 60);
            }
            GameObject capGo = GameObject.Find("MiniBoss_Captain");
            if (capGo != null)
            {
                Vector3 c = capGo.transform.position;
                yield return CamShot(c + new Vector3(-3f, 2.6f, -8f), c + Vector3.up * 1.4f, "miniboss_camp", 40);
            }
            GameObject faGo = GameObject.Find("MiniBoss_ForestArcher");
            if (faGo != null)
            {
                Vector3 c = faGo.transform.position;
                yield return CamShot(c + new Vector3(3f, 2.8f, -9f), c + Vector3.up * 1.6f, "miniboss_forest", 40);
            }
            GameObject patrol2 = GameObject.Find("Patrol_2");
            if (patrol2 != null)
            {
                Vector3 c = patrol2.transform.position;
                yield return CamShot(c + new Vector3(8f, 7f, -16f), c + Vector3.up * 1f, "patrol_route", 40);
            }
            if (hud != null) hud.enabled = true;
            GameObject campGo2 = GameObject.Find("Camp_East");
            GameObject windGo = GameObject.Find("WindCurrent_Camp_to_Storm");
            if (campGo2 != null && windGo != null && stormModel != null)
            {
                foreach (var e in campGo2.GetComponentsInChildren<SkyCrossing.Enemies.EnemyBrain>())
                {
                    var eh = e.GetComponent<SkyCrossing.Core.HealthComponent>();
                    if (eh != null && !eh.IsDead) eh.TakeDamage(new SkyCrossing.Core.DamageInfo(99999f, SkyCrossing.Core.Team.Player, e.transform.position));
                }
                for (int i = 0; i < 30; i++) yield return null;
                var wc = windGo.GetComponent<SkyCrossing.World.WindCurrent>();
                var hero2 = PlayerController.Controlled;
                hero2.Teleport(wc.EntryPosition, Quaternion.identity);
                float tEnd = Time.realtimeSinceStartup + 25f;
                bool landed = false;
                while (Time.realtimeSinceStartup < tEnd)
                {
                    yield return null;
                    if (hero2.State == MoveState.Ground && hero2.transform.position.y > stormModel.transform.position.y - 3f) { landed = true; break; }
                }
                for (int i = 0; i < 90; i++) yield return null;
                Debug.Log($"[Fix14] 風の道の到着：{(landed ? "島の上に着いた" : "着かなかった")} 高さ {hero2.transform.position.y:0.0}（上面 {stormModel.transform.position.y:0.0}）");
                if (orbit != null) orbit.enabled = false;
                Vector3 hp2 = hero2.transform.position;
                cam.fieldOfView = 60f;
                cam.transform.position = hp2 + new Vector3(0f, 6f, -14f);
                cam.transform.rotation = Quaternion.LookRotation(hp2 + Vector3.up * 1.2f - cam.transform.position);
                for (int i = 0; i < 20; i++) yield return null;
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, "storm_arrival_all3.png"));
                yield return null;
                yield return null;
            }

            // ---- 設計案14 S7：頭の技（予告の画像）----
            var bossGo = GameObject.Find("SkyPirateBoss");
            var bossSk = bossGo != null ? bossGo.GetComponent<SkyCrossing.Enemies.StormBoss>() : null;
            if (bossSk != null && PlayerController.Controlled != null)
            {
                bossSk.enabled = false;
                PlayerController hero3 = PlayerController.Controlled;
                hero3.GetComponent<SkyCrossing.Core.HealthComponent>().SetInvulnerable(120f);
                Vector3 sc3 = GameObject.Find("StormIsland").transform.position;
                hero3.Teleport(sc3 + new Vector3(0f, 1.5f, -10f), Quaternion.identity);
                for (int i = 0; i < 30; i++) yield return null;
                bossSk.ForceLeapSlam(hero3.transform.position);
                for (int i = 0; i < 40; i++) yield return null;
                Vector3 bp = bossGo.transform.position;
                yield return CamShot(sc3 + new Vector3(-6f, 14f, -26f), Vector3.Lerp(bp, hero3.transform.position, 0.5f), "boss_leap_telegraph", 5);
                for (int i = 0; i < 150; i++) yield return null;
                bossSk.ForceSpinDash(Vector3.back);
                for (int i = 0; i < 45; i++) yield return null;
                bp = bossGo.transform.position;
                yield return CamShot(bp + new Vector3(-8f, 8f, -12f), bp + Vector3.back * 6f, "boss_spin_dash", 3);
                for (int i = 0; i < 240; i++) yield return null;
                if (hud != null) hud.enabled = true;
                bossSk.ForceUltimate();
                for (int i = 0; i < 130; i++) yield return null;
                yield return CamShot(sc3 + new Vector3(0f, 34f, -16f), sc3, "boss_ultimate_safezones", 2);
            }

            Application.Quit(0);
        }
    }
}
