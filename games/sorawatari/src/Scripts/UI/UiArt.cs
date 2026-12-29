using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace SkyCrossing.UI
{
    /// <summary>
    /// 自作のUI絵（Resources/UI）を読む係。絵は Tools/gen_ui_art.py で作る（外部素材なし）。
    /// 9分割の絵なので、どの大きさに伸ばしても角の飾りは崩れない。1回読んだ絵は使い回す。
    /// </summary>
    public static class UiArt
    {
        private static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();

        public static Sprite Get(string name)
        {
            if (Cache.TryGetValue(name, out Sprite s) && s != null)
            {
                return s;
            }
            s = Resources.Load<Sprite>("UI/" + name);
            Cache[name] = s;
            return s;
        }

        private static readonly float[] Xs = new float[4], Ys = new float[4], Us = new float[4], Vs = new float[4];

        public static bool Available => Get("panel_fur") != null && Get("btn_n") != null;

        /// <summary>画像に絵をはめる（9分割）。pxMult が大きいほど、角の飾りは小さくなる。</summary>
        public static void Skin(Image img, string sprite, float pxMult, Color color)
        {
            Sprite s = Get(sprite);
            if (img == null || s == null)
            {
                return;
            }
            img.sprite = s;
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = Mathf.Max(0.1f, pxMult);
            img.color = color;
        }

        /// <summary>OnGUI で 9分割の絵を描く。borderScale で角の大きさを変える（枠が小さいときは自動で縮める）。</summary>
        public static void DrawSliced(Rect r, string sprite, Color color, float borderScale)
        {
            Sprite s = Get(sprite);
            if (s == null || Event.current.type != EventType.Repaint)
            {
                return;
            }
            Texture2D t = s.texture;
            Vector4 b = s.border;   // x=左 y=下 z=右 w=上（px）
            float tw = t.width, th = t.height;
            float bl = b.x * borderScale, br = b.z * borderScale, bt = b.w * borderScale, bb = b.y * borderScale;
            if (bl + br > r.width) { float k = r.width / (bl + br); bl *= k; br *= k; }
            if (bt + bb > r.height) { float k = r.height / (bt + bb); bt *= k; bb *= k; }
            // 毎コマ新しい配列を作らない（メモリの確保を減らす）
            float[] xs = Xs, ys = Ys, us = Us, vs = Vs;
            xs[0] = r.x; xs[1] = r.x + bl; xs[2] = r.xMax - br; xs[3] = r.xMax;
            ys[0] = r.y; ys[1] = r.y + bt; ys[2] = r.yMax - bb; ys[3] = r.yMax;
            us[0] = 0f; us[1] = b.x / tw; us[2] = 1f - b.z / tw; us[3] = 1f;
            vs[0] = 1f; vs[1] = 1f - b.w / th; vs[2] = b.y / th; vs[3] = 0f;   // 画面の上から下
            Color old = GUI.color;
            GUI.color = color;
            for (int j = 0; j < 3; j++)
            {
                for (int i = 0; i < 3; i++)
                {
                    var dst = new Rect(xs[i], ys[j], xs[i + 1] - xs[i], ys[j + 1] - ys[j]);
                    if (dst.width <= 0f || dst.height <= 0f) continue;
                    var src = new Rect(us[i], vs[j + 1], us[i + 1] - us[i], vs[j] - vs[j + 1]);
                    GUI.DrawTextureWithTexCoords(dst, t, src, true);
                }
            }
            GUI.color = old;
        }
    }
}
