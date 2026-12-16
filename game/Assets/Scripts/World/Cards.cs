using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace BigTangle
{
    /// <summary>The postcards that are lying about in town. (The others are inside the ball.) They glint now and then; reading one takes it away.</summary>
    public sealed class Cards : MonoBehaviour
    {
        sealed class Card
        {
            public string id,
                place;
            public Vector3 at,
                turn;
            public float size = 0.62f;
            public int day;
            public Transform t;
            public float glint;
            public Interactable ask;
        }

        /// <summary>Where they are, in the space of a place (or of the world).</summary>
        static Card[] Set() =>
            new Card[]
            {
                new()
                {
                    id = "p1",
                    place = "booth",
                    at = new(-0.52f, 1.62f, 0.83f),
                    turn = new(-2, -24, 7),
                },
                new()
                {
                    id = "p4",
                    place = "diner",
                    at = new(3.02f, 2.42f, 1.36f),
                    turn = new(0, 4, -6),
                },
                new()
                {
                    id = "p5",
                    place = "gift",
                    at = new(3.08f, 1.42f, 1.52f),
                    turn = new(-12, 4, 3),
                    size = 0.56f,
                },
                new()
                {
                    id = "p6",
                    place = "tower",
                    at = new(0, 15.15f, -2.66f),
                    turn = new(0, 180, 5),
                    size = 0.8f,
                },
                new()
                {
                    id = "p8",
                    at = new(-28.1f, 0.80f, -15.7f),
                    turn = new(-90, 40, 0),
                    size = 0.66f,
                },
                new()
                {
                    id = "p10",
                    place = "motel",
                    at = new(-5.65f, 0.80f, -1.7f),
                    turn = new(-82, 150, 0),
                    size = 0.62f,
                },
                new()
                {
                    id = "p11",
                    at = new(-7.4f, 1.18f, -35.6f),
                    turn = new(0, 140, 4),
                    day = 3,
                    size = 0.6f,
                },
            };

        Card[] cards;
        Vector3 mail;
        float tick;
        readonly List<Card> left = new();

        /// <summary>World positions of the cards that can be found now (for the pilot).</summary>
        public IEnumerable<(string id, Vector3 at)> Here
        {
            get
            {
                foreach (var c in left)
                    if (Ready(c))
                        yield return (c.id, c.t.position);
            }
        }

        /// <summary>The card itself, while it is there.</summary>
        public Transform Of(string id) => left.Find(c => c.id == id)?.t;

        void Start()
        {
            cards = Set();
            foreach (var c in cards)
            {
                if (Game.I.Save.cards.Contains(c.id))
                    continue;
                var p = c.place == null ? null : Town.Find(c.place);
                if (c.place != null && p?.go == null)
                    continue;
                var g = Lib.Make("postcard", p != null ? p.go.transform : transform);
                c.t = g.transform;
                c.t.localPosition = c.at;
                c.t.localRotation = Quaternion.Euler(c.turn);
                c.t.localScale = Vector3.one * c.size;
                if (c.id == "p11")
                    c.t.position += c.t.forward * 0.335f;
                var card = c;
                c.ask = Interactable.On(g, Vector3.zero, () => Ready(card) && Seen(card) ? "Read the postcard" : null, () => Take(card), 2.7f);
                c.ask.Size = 0.35f;
                left.Add(c);
                Town.I.Coarse(g);
                g.SetActive(Ready(c));
                c.glint = Random.value * 3;
            }
            Bus.OnPostcard += Read;
        }

        void OnDestroy() => Bus.OnPostcard -= Read;

        static bool Ready(Card c) => Game.I.Save.day >= c.day && (c.place == null || Town.Find(c.place).Open) && !Game.I.Save.cards.Contains(c.id);

        /// <summary>Not through a wall.</summary>
        static bool Seen(Card c) => !Physics.Linecast(Player.I.Eye, c.t.position + c.t.forward * 0.12f, 1 << Layers.Solid, QueryTriggerInteraction.Ignore);

        void Take(Card c)
        {
            if (!Ready(c))
                return;
            Fx.Sparkle(c.t.position, new Color(1, 0.9f, 0.6f), 14, 0.25f);
            Game.I.Postcard(c.id);
        }

        void Read(string id)
        {
            for (int i = left.Count - 1; i >= 0; i--)
                if (left[i].id == id)
                {
                    StartCoroutine(Gone(left[i].t));
                    left.RemoveAt(i);
                }
        }

        IEnumerator Gone(Transform t)
        {
            Destroy(t.GetComponent<Interactable>());
            var s = t.localScale;
            for (float k = 0; k < 1; k += Time.unscaledDeltaTime / 0.22f)
            {
                t.localScale = s * (k < 0.35f ? 1 + k : 1.35f * (1 - (k - 0.35f) / 0.65f));
                yield return null;
            }
            Destroy(t.gameObject);
        }

        void Update()
        {
            if ((tick -= Time.deltaTime) > 0)
                return;
            tick = 0.1f;
            if (!Player.I)
                return;
            foreach (var c in left)
            {
                var on = Ready(c);
                if (c.t.gameObject.activeSelf != on)
                {
                    c.t.gameObject.SetActive(on);
                    if (on && Game.I.Ready)
                        Fx.Sparkle(c.t.position, new Color(1, 0.9f, 0.6f), 10, 0.3f);
                }
                if (!on || (c.t.position - Player.I.Eye).sqrMagnitude > 18 * 18)
                    continue;
                if ((c.glint -= 0.1f) < 0)
                {
                    c.glint = Random.Range(1.6f, 2.8f);
                    var at = c.t.position + c.t.forward * 0.06f + c.t.right * Random.Range(-0.12f, 0.12f) + c.t.up * Random.Range(-0.06f, 0.08f);
                    Fx.Glow(at, new Color(1, 0.95f, 0.75f), 0.34f, 0.5f);
                    Fx.Sparkle(at, new Color(1, 0.92f, 0.66f), 2, 0.08f);
                }
            }
        }
    }
}
