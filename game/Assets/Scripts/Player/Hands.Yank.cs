using UnityEngine;

namespace BigTangle
{
    /// <summary>
    /// The pull of a loose strap as one sees it: a free glove darts out to the strap, closes around it and yanks it towards the belly, as long as the
    /// strap needs to get there. Whoever pulls one after the other hauls hand over hand: then the right one joins in and the shears hang low.
    /// </summary>
    public sealed partial class Hands
    {
        Haul left,
            right;

        /// <summary>0..1: how far the shears are out of the way because one of their hands is needed for the rope.</summary>
        float low,
            lowV;
        float lastYank = -9;

        /// <summary>Pulls at this place in the world. Call it together with Ball.Pull: the glove arrives at the belly when the strap does. s: what it holds then.</summary>
        internal void Yank(Vector3 at, Strap s = null)
        {
            if (!rig)
                return;
            Gloves();
            bool quick = Time.time - lastYank < 0.42f;
            lastYank = Time.time;
            var eye = P.Cam.transform.InverseTransformPoint(at);
            var h =
                quick ? (left.Left <= right.Left ? left : right)
                : eye.x > 0.42f * eye.z ? right // the left arm does not get that far across
                : left;
            h.Go(s, eye, quick ? 0.085f : 0.12f, quick ? 0.23f : 0.3f);
        }

        /// <summary>Moves the gloves, every frame.</summary>
        void Hauling(float dt)
        {
            left.Move(dt);
            right.Move(dt);
            Tub(dt);
            float sink =
                right.Busy || both && (left.Busy || Catching) ? 1
                : Says == Sign.Pull && swing < 0 && stay <= 0 ? 0.36f // out of the view of what hangs there
                : 0;
            Spring(ref low, ref lowV, sink, sink is > 0 and < 1 || low < 0.4f ? 12 : 24, 0.9f, dt);
        }

        /// <summary>Puts the two gloves together, once. The shears do it when they come up for the first time, so that the first pull does not stumble.</summary>
        void Gloves()
        {
            if (left != null)
                return;
            left = new Haul(rig, -1);
            right = new Haul(rig, 1);
            Weave();
            rig.gameObject.AddComponent<Hauler>();
        }

        /// <summary>Keeps the gloves going, whatever the hands themselves are busy with.</summary>
        sealed class Hauler : MonoBehaviour
        {
            void Update() => I.Hauling(Time.deltaTime);
        }

        /// <summary>One glove that can reach, close and pull.</summary>
        sealed class Haul
        {
            readonly Transform open,
                shut;
            readonly Mesh hank;
            readonly Color32[] dye = new Color32[Rows * Ropes * Plies * Around];
            readonly GameObject rope;
            int kind = -1;
            readonly float side;
            readonly Quaternion openGrip,
                shutGrip;
            Vector3 from,
                to,
                by,
                now;
            Quaternion turn = Quaternion.identity;
            float t = 9,
                reach = 0.12f,
                yank = 0.3f;

            /// <summary>Where it waits in front of the camera and where it goes in the end: both out of the picture. On the way there it hands the rope to the ball of twine, see StrapStage.Places.</summary>
            static readonly Vector3 Rest = new(0.36f, -0.50f, 0.36f),
                Away = new(0.20f, -0.66f, 0.50f),
                Skein = new(-0.06f, -0.37f, 0.74f);

            public bool Busy => t < reach + yank;

            /// <summary>How many seconds it is still busy.</summary>
            public float Left => Mathf.Max(0, reach + yank - t);

            public Haul(Transform rig, float side)
            {
                this.side = side;
                var part = side < 0 ? "hand_l" : "hand_r";
                // the same hand twice: flat, and as it holds a bar. Where each was modelled and which way its back looks there: see art/models/tools.py
                open = Take(rig, "empty_hands", part, new Vector3(-0.25f + 0.205f * side, 0, 0.03f));
                shut = Take(rig, "shears_3", part, new Vector3(side < 0 ? -0.4f : 0, 0, 0));
                openGrip = Wrist(open, new Vector3(0.303f * side, -0.940f, 0.199f));
                shutGrip = Wrist(shut, new Vector3(0.8f * side, -0.6f, 0));
                var bar = new Vector3(-0.26f * side, 0.12f, 1);
                hank = Hank();
                rope = new GameObject("Hank");
                rope.AddComponent<MeshFilter>().sharedMesh = hank;
                var r = rope.AddComponent<MeshRenderer>();
                r.sharedMaterial = Lib.I.view;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                rope.transform.SetParent(shut, false);
                rope.transform.localRotation = Quaternion.LookRotation(bar, new Vector3(0.8f * side, -0.6f, 0));
                now = Place(Rest);
            }

            const int Rows = 15,
                Ropes = 3,
                Plies = 3,
                Around = 5;

            /// <summary>What the fist holds: three ends of twine side by side, along Z, that spread where they leave it. Dress gives them the colours.</summary>
            static Mesh Hank()
            {
                int n = Rows * Ropes * Plies * Around,
                    k = 0;
                var v = new Vector3[n];
                var normal = new Vector3[n];
                var fx = new Vector2[n];
                var tri = new int[(Rows - 1) * Ropes * Plies * Around * 6];
                for (int rope = 0; rope < Ropes; rope++)
                for (int ply = 0; ply < Plies; ply++)
                for (int row = 0; row < Rows; row++)
                {
                    float z = Mathf.Lerp(-0.13f, 0.17f, row / (Rows - 1f)),
                        outside = Mathf.Max(0, Mathf.Abs(z) - 0.045f),
                        a = rope * 2.094f + 0.5f + z * 5,
                        twist = ply * 2.094f + rope + z * 62,
                        thin = row == 0 || row == Rows - 1 ? 0.35f : 1;
                    var middle =
                        new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0) * (0.0135f + outside * 0.24f)
                        + new Vector3(0, -2.2f * outside * outside, z)
                        + new Vector3(Mathf.Cos(twist), Mathf.Sin(twist), 0) * 0.0068f;
                    for (int i = 0; i < Around; i++)
                    {
                        float b = i * Mathf.PI * 2 / Around;
                        int at = ((rope * Plies + ply) * Rows + row) * Around + i;
                        normal[at] = new Vector3(Mathf.Cos(b), Mathf.Sin(b), 0);
                        v[at] = middle + normal[at] * (0.0082f * thin);
                        fx[at] = new Vector2(0, 3.5f / 8); // wool, see Prop.hlsl
                        if (row == Rows - 1)
                            continue;
                        int next = at - i + (i + 1) % Around;
                        tri[k++] = at;
                        tri[k++] = next;
                        tri[k++] = at + Around;
                        tri[k++] = next;
                        tri[k++] = next + Around;
                        tri[k++] = at + Around;
                    }
                }
                return new Mesh
                {
                    name = "Hank",
                    vertices = v,
                    normals = normal,
                    uv = new Vector2[n],
                    uv2 = fx,
                    triangles = tri,
                };
            }

            /// <summary>The twine in the fist is of the kind that comes off the ball.</summary>
            void Dress(Strap s)
            {
                rope.SetActive(s != null);
                if (s == null || s.kind == kind)
                    return;
                kind = s.kind;
                Fx.Plies(s, out var tone, out var odd);
                for (int i = 0; i < dye.Length; i++)
                {
                    Color32 c = i / (Rows * Around) % Plies == 2 ? odd : tone;
                    // dark in the grooves, that is where a ply looks at the middle of its rope
                    float turn =
                        i / (Rows * Around) % Plies * 2.094f + i / (Rows * Around * Plies) + Mathf.Lerp(-0.13f, 0.17f, i / Around % Rows / (Rows - 1f)) * 62;
                    c.a = (byte)Mathf.Lerp(70, 255, 0.5f + 0.7f * Mathf.Cos(turn - i % Around * Mathf.PI * 2 / Around));
                    dye[i] = c;
                }
                hank.colors32 = dye;
            }

            /// <summary>The wrist stays straight: the arm of the model gets to lie where the arm is, and the back of the hand looks where it should.</summary>
            static Quaternion Wrist(Transform holder, Vector3 back) =>
                Quaternion.Inverse(Quaternion.LookRotation(holder.InverseTransformDirection(holder.GetComponentInChildren<Sleeve>(true).Way), back));

            Vector3 Place(Vector3 v) => new(v.x * side, v.y, v.z);

            /// <summary>One hand of a tool by itself, so that it holds at its own origin.</summary>
            static Transform Take(Transform rig, string tool, string part, Vector3 at)
            {
                var all = new GameObject("Model").transform;
                var g = Lib.Make(tool, all, Lib.I.view);
                g.transform.localRotation = Quaternion.Euler(0, 180, 0) * g.transform.localRotation;
                var holder = new GameObject(tool + " " + part).transform;
                var hand = Lib.Part(g.transform, part);
                holder.position = at;
                hand.SetParent(holder, true);
                Destroy(all.gameObject);
                foreach (var r in holder.GetComponentsInChildren<Renderer>())
                {
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    r.receiveShadows = false;
                }
                holder.SetParent(rig, false);
                Sleeve.Dress(holder);
                holder.gameObject.SetActive(false);
                return holder;
            }

            /// <summary>eye: the strap as the camera sees it. Seconds to get there and seconds to pull.</summary>
            public void Go(Strap s, Vector3 eye, float reach, float yank)
            {
                Dress(s);
                if (!Busy)
                    now = Place(Rest);
                from = now;
                t = 0;
                this.reach = reach;
                this.yank = yank;
                // beside the spot the player looks at, not on it
                var d = Mathf.Max(0.3f, eye.z);
                float x = Mathf.Clamp(eye.x / d + 0.16f * side, side < 0 ? -0.62f : 0.02f, side < 0 ? 0.24f : 0.62f),
                    y = Mathf.Clamp(eye.y / d - 0.12f, -0.42f, 0.12f);
                to = new Vector3(x, y, 1) * 0.60f;
                by = (Skein + new Vector3(0.09f * side, 0, 0) - 0.16f * to - 0.36f * Place(Away)) / 0.48f; // so that it is there after six tenths of the way
            }

            /// <summary>roll: how far the back of the hand is turned from looking up to looking at the player, 0..1.</summary>
            Quaternion Turn(float roll) =>
                Quaternion.LookRotation(
                    Sleeve.Arm(now, side) - now,
                    Vector3.Slerp(new Vector3(0.2f * side, 0.9f, -0.4f), new Vector3(0.55f * side, 0.25f, -0.8f), roll)
                );

            public void Move(float dt)
            {
                if (t > 8)
                    return;
                t += dt;
                bool there = t >= reach * 0.9f;
                if (t < reach)
                {
                    var k = t / reach;
                    k = 1 - (1 - k) * (1 - k);
                    now = Vector3.Lerp(from, to, k) + new Vector3(0, 0.05f * Mathf.Sin(k * Mathf.PI), 0);
                    turn = Turn(0);
                }
                else
                { // it holds on for a blink, the arm tightens, then everything comes at once
                    var k = Mathf.Clamp01((t - reach) / yank);
                    k = k * k * (2.2f - 1.2f * k);
                    now = (1 - k) * (1 - k) * to + 2 * k * (1 - k) * by + k * k * Place(Away);
                    turn = Turn(0.35f + 0.65f * k);
                }
                bool show = t < reach + yank && !Game.HideHands;
                if (!show && !Busy)
                    t = 9;
                Set(open, show && !there, openGrip);
                Set(shut, show && there, shutGrip);
            }

            void Set(Transform hand, bool on, Quaternion grip)
            {
                if (hand.gameObject.activeSelf != on)
                    hand.gameObject.SetActive(on);
                if (on)
                    hand.SetLocalPositionAndRotation(now, turn * grip);
            }
        }
    }
}
