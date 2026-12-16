using UnityEngine;

namespace BigTangle
{
    /// <summary>
    /// The end of a pull: the free hand comes back with the basket and holds it under the ball of twine that winds itself up there. The ball bursts, and the little ones drop
    /// in. The shears stay in the other hand, so the next strap does not have to wait. Whoever pulls one after the other has no hand free for it: then they just fly in.
    /// It never hides the strap that comes next.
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

        /// <summary>The last strap is in the basket, and that is down again: the lower left corner is free for somebody who talks.</summary>
        public bool Settled => !Catching && inAir == 0 && Ball.I.Winding <= 0 && clearing <= 0 && !(left?.Busy ?? false);

        /// <summary>Not a moment for anything else that needs a hand.</summary>
        bool Hauls => left != null && (left.Busy || right.Busy) || inAir > 0 || Ball.I.Winding > 0;

        /// <summary>Lets the pieces of the last strap come to the basket.</summary>
        void Claim()
        {
            int was = inAir;
            inAir = Loose.I.Claim(E.BasketSize - E.BasketCount);
            if (was > 0 && inAir == 0 && tubUp > 0.5f)
                tubStay = 0.16f; // a blink, to see what is in it
        }

        void Tub(float dt)
        {
            tubStay -= dt;
            if (tellFull && Settled)
            {
                tellFull = false;
                if (E.BasketCount >= E.BasketSize)
                    Game.Bark(Full);
            }
            tubPop = Mathf.MoveTowards(tubPop, 0, dt * 7);
            bool free = now != null && now.name.StartsWith("shears") && !left.Busy && !right.Busy && swing < 0 && !Controls.Cut && !again && Game.Playing,
                want = free && !(Whole != null && BehindTub(TargetAt)) && ((Ball.I.Winding > 0.6f || inAir > 0) && E.BasketCount < E.BasketSize || tubStay > 0); // a full one stays where it is
            Spring(ref tubUp, ref tubV, want ? 1 : 0, want ? 26 : 20, 0.8f, dt);
            bool show = tubUp > 0.02f && !Game.HideHands;
            if (tub.name != Basket)
                Weave();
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

        /// <summary>Makes the basket for the left hand, and the twine in it.</summary>
        void Weave()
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
            Pile(tub);
        }
    }
}
