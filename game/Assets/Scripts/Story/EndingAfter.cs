using UnityEngine;

namespace BigTangle
{
    /// <summary>What is left when the story is over: a chalkboard at the gate for whoever wants to wind it all up again, and, if the hands were opened, a very small light on the water tower every night.</summary>
    public sealed class EndingAfter : MonoBehaviour
    {
        static readonly Vector3 Board = new(-3.1f, 0, -34.2f);
        GameObject board,
            star;
        Pearl guest;
        Interactable hello;
        Transform halo;
        float show,
            hop = 5;
        Vector3 seat;
        int met;
        static readonly Color Warm = new(1, 0.84f, 0.58f);
        static readonly string[] Lines =
        {
            "She came back to see how the string is doing.",
            "She looks well. She looks very well.",
            "You can tell me what she said. I won't write it down.",
        };

        void Update()
        {
            if (Game.I == null || !Game.I.Ready || !Player.I)
                return;
            if (!Game.I.Save.finished || Ending.I.Running)
            {
                Clear();
                return;
            }
            if (!board)
                Build();
            if (!Game.I.Save.pearlFree)
                return;
            float dt = Mathf.Min(Time.deltaTime, 0.05f),
                want = DayLight.Night > 0.35f ? 1 : 0;
            show = Mathf.MoveTowards(show, want, dt * 0.25f);
            bool on = show > 0.01f;
            if (star.activeSelf != on)
                star.SetActive(on);
            if (!on)
                return;
            var cam = Player.I.Cam.transform;
            var eye = cam.position;
            float far = (eye - seat).magnitude,
                time = Time.time;
            bool near = far < 26;
            if (guest.gameObject.activeSelf != near)
                guest.gameObject.SetActive(near);
            hop -= dt;
            var bob = seat + Vector3.up * ((1 - EndingKit.Ease(show)) * 9);
            guest.transform.position = bob;
            guest.Flap = 1 - Mathf.Clamp01(show * 4 - 3);
            guest.Gaze = far < 9 ? null : Ball.Centre + Vector3.up * 4;
            if (near && hop < 0)
            {
                hop = Random.Range(7f, 13f);
                guest.Hop();
                if (far < 12)
                    guest.Coo(0.35f, 1.05f);
            }
            halo.position = bob + Vector3.up * 0.2f;
            halo.rotation = cam.rotation;
            halo.localScale = Vector3.one * (Mathf.Lerp(0.7f, 3.4f, Mathf.InverseLerp(4, 50, far)) * show * (0.92f + 0.08f * Mathf.Sin(time * 1.7f)));
        }

        void Build()
        {
            board = Town.I.Put("chalkboard", Board, 14, true);
            Drawing();
            Interactable.On(board, Vector3.up * 0.8f, () => Hands.I.Carrying ? null : "Wind it all up again", () => Ui.Open(Panel.Ending, "again"), 2.6f);
            if (!Game.I.Save.pearlFree)
                return;
            star = new GameObject("A light on the tower");
            star.transform.SetParent(transform, false);
            var d = Quaternion.AngleAxis(-24, Vector3.up) * Tower.I.transform.forward;
            seat = Tower.Top + d * 3.74f + Vector3.up * 1.06f;
            guest = Pearl.Make(star.transform);
            guest.Now = Pearl.Mood.Calm;
            guest.Scale = 0.62f;
            guest.transform.SetPositionAndRotation(seat, Quaternion.LookRotation(-d));
            guest.Glow.range = 6;
            guest.Lift = 0.45f;
            var g = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(g.GetComponent<Collider>());
            g.name = "Halo";
            halo = g.transform;
            halo.SetParent(star.transform, false);
            var m = g.GetComponent<MeshFilter>().mesh;
            m.colors = new[] { Warm, Warm, Warm, Warm };
            var r = g.GetComponent<MeshRenderer>();
            r.sharedMaterial = Lib.I.glow;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            hello = Interactable.On(guest.gameObject, Vector3.up * 0.25f, () => show > 0.9f ? "Say hello" : null, Hello, 2.6f);
            hello.Size = 0.5f;
            star.SetActive(false);
        }

        /// <summary>Somebody drew the ball on both sides of the board, with an arrow around it, and a question.</summary>
        void Drawing()
        {
            var k = new EndingKit();
            Color chalk = new(0.95f, 0.92f, 0.84f),
                rose = new(0.96f, 0.62f, 0.56f);
            var o = new Vector2(0, 0.10f);
            static Vector2[] Arc(Vector2 c, float rx, float ry, float turn, float from, float to, int n)
            {
                var p = new Vector2[n + 1];
                for (int i = 0; i <= n; i++)
                {
                    float a = Mathf.Lerp(from, to, i / (float)n) * Mathf.Deg2Rad,
                        t = turn * Mathf.Deg2Rad,
                        r = 1 + 0.03f * Mathf.Sin(a * 3 + rx * 40);
                    var q = new Vector2(Mathf.Cos(a) * rx, Mathf.Sin(a) * ry) * r;
                    p[i] = c + new Vector2(q.x * Mathf.Cos(t) - q.y * Mathf.Sin(t), q.x * Mathf.Sin(t) + q.y * Mathf.Cos(t));
                }
                return p;
            }
            for (int side = 0; side < 2; side++)
            {
                k.At =
                    Matrix4x4.Rotate(Quaternion.Euler(0, side * 180, 0))
                    * Matrix4x4.Translate(new Vector3(0, 0.55f, 0.145f))
                    * Matrix4x4.Rotate(Quaternion.Euler(-13, 0, 0))
                    * Matrix4x4.Translate(new Vector3(0, 0.08f, side == 0 ? 0.025f : 0.006f));
                k.Chalk(0.011f, chalk, Arc(o, 0.135f, 0.135f, 0, 10, 375, 26));
                for (int i = 0; i < 3; i++)
                {
                    k.Chalk(0.008f, chalk, Arc(o, 0.13f, 0.045f + i * 0.035f, 32, 184, 356, 12));
                    if (i < 2)
                        k.Chalk(0.008f, chalk, Arc(o, 0.13f, 0.04f + i * 0.045f, -48, 14, 168, 12));
                }
                k.Chalk(0.012f, rose, Arc(o, 0.205f, 0.205f, 0, 235, -42, 24));
                var tip = Arc(o, 0.205f, 0.205f, 0, -42, -42, 1)[0];
                k.Chalk(0.012f, rose, tip + new Vector2(0.052f, 0.028f), tip, tip + new Vector2(-0.004f, 0.062f)); // it goes around, and around
                float x = -0.205f;
                foreach (var glyph in Letters)
                {
                    foreach (var line in glyph)
                    {
                        var p = new Vector2[line.Length / 2];
                        for (int i = 0; i < p.Length; i++)
                            p[i] = new Vector2(x + line[i * 2] * 0.052f, -0.285f + line[i * 2 + 1] * 0.095f + x * 0.05f);
                        k.Chalk(0.012f, chalk, p);
                    }
                    x += 0.075f;
                }
            }
            k.Object("Chalk", board.transform);
        }

        static readonly float[][] A = { new[] { 0, 0, 0.5f, 1, 1, 0 }, new[] { 0.2f, 0.38f, 0.8f, 0.36f } };
        static readonly float[][][] Letters =
        {
            A,
            new[] { new[] { 1, 0.8f, 0.7f, 1, 0.3f, 1, 0, 0.7f, 0, 0.3f, 0.3f, 0, 0.7f, 0, 1, 0.25f, 1, 0.5f, 0.6f, 0.5f } },
            A,
            new[] { new[] { 0.5f, 0, 0.5f, 1 } },
            new[] { new[] { 0, 0, 0, 1, 1, 0, 1, 1f } },
            new[] { new[] { 0.1f, 0.75f, 0.3f, 1, 0.7f, 1, 0.9f, 0.75f, 0.8f, 0.55f, 0.5f, 0.42f, 0.5f, 0.27f }, new[] { 0.5f, 0.08f, 0.5f, 0 } },
        };

        void Hello()
        {
            guest.Hop();
            guest.Coo(0.75f, 1.1f);
            guest.Arms = 1;
            Invoke(nameof(Down), 1.2f);
            hop = 6;
            Fx.Sparkle(guest.Face, Warm, 14, 0.3f);
            Sfx.Play("pluck_" + (6 + met % 4).ToString("00"), seat, 0.4f, 1, 0);
            if (met < Lines.Length)
                Bus.Say(Speaker.Dot, Lines[met]);
            met++;
        }

        void Down()
        {
            if (guest)
                guest.Arms = 0;
        }

        void Clear()
        {
            if (board)
                Destroy(board);
            if (star)
                Destroy(star);
            board = star = null;
            show = 0;
        }
    }
}
