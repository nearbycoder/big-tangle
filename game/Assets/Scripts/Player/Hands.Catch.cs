using UnityEngine;

namespace BigTangle
{
    /// <summary>
    /// The end of a pull: the free hand comes back with the basket and holds it under the ball of twine that winds itself up there. The ball bursts, and the little ones drop
    /// in. The shears stay in the other hand, so the next strap does not have to wait. Whoever pulls one after the other has no hand free for it: then they just fly in.
    /// </summary>
    public sealed partial class Hands
    {
        Tool tub;
        float tubUp,
            tubV,
            tubPop,
            tubStay;
        int inAir; // so many pieces of the last strap are on their way

        /// <summary>The basket is held out with the left hand.</summary>
        bool Catching => tubUp > 0.02f;

        /// <summary>Not a moment for anything else that needs a hand.</summary>
        bool Hauls => left != null && (left.Busy || right.Busy) || inAir > 0 || Ball.I.Winding > 0;

        /// <summary>Lets the pieces of the last strap come to the basket.</summary>
        void Claim()
        {
            int was = inAir;
            inAir = Loose.I.Claim(E.BasketSize - E.BasketCount);
            if (was > 0 && inAir == 0)
                tubStay = 0.16f; // a blink, to see what is in it
        }

        void Tub(float dt)
        {
            tubStay -= dt;
            tubPop = Mathf.MoveTowards(tubPop, 0, dt * 7);
            bool free = now != null && now.name.StartsWith("shears") && !left.Busy && !right.Busy && swing < 0 && !Controls.Cut && !again && Game.Playing,
                want = free && (Ball.I.Winding > 0.6f && E.BasketCount < E.BasketSize || inAir > 0 || tubStay > 0);
            Spring(ref tubUp, ref tubV, want ? 1 : 0, want ? 26 : 20, 0.8f, dt);
            bool show = tubUp > 0.02f && !Game.HideHands;
            if (show && (tub == null || tub.name != Basket))
            {
                if (tub != null)
                    Destroy(tub.go);
                tub = Build(Basket);
                var other = Lib.Part(tub.go.transform, "hand_r");
                if (other)
                {
                    other.SetParent(null, false); // it holds the shears
                    Destroy(other.gameObject);
                }
                Sleeve.Dress(tub.go.transform);
            }
            if (tub == null)
                return;
            if (tub.go.activeSelf != show)
                tub.go.SetActive(show);
            if (!show)
                return;
            tub.go.transform.SetLocalPositionAndRotation(
                tub.home + new Vector3(-0.03f, 0.02f - (1 - tubUp) * 0.42f + tubPop * 0.016f, 0.05f),
                Quaternion.Euler(-4 + (1 - tubUp) * 24 + tubPop * 2.5f, 0, (1 - tubUp) * 16)
            );
            Fill(tub, E.BasketCount / (float)Mathf.Max(1, E.BasketSize), tubPop);
        }

        /// <summary>How full a basket looks, and with what.</summary>
        void Fill(Tool t, float full, float pop)
        {
            if (!t.fill)
                return;
            t.fill.gameObject.SetActive(full > 0.01f);
            t.fill.localScale = new Vector3(1, Mathf.Lerp(0.12f, 1, full) * (1 + pop * 0.05f), 1);
            Dye(t);
        }
    }
}
