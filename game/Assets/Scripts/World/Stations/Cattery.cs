using UnityEngine;

namespace BigTangle
{
    /// <summary>Where the cats live until they get a job. The cats themselves (on the posts, in the windows) belong to Cats.</summary>
    public sealed class Cattery : Station
    {
        protected override void Start()
        {
            base.Start();
            var i = Interactable.On(
                gameObject,
                new Vector3(0, 1.15f, 1.9f),
                () =>
                    !Place.Open ? null
                    : Cats.I && Cats.I.Working > 0 ? "See the cats"
                    : "Hire a cat",
                () =>
                {
                    Sfx.Play("cat_meow", transform.position + Vector3.up, 0.7f);
                    Ui.Open(Panel.Cattery);
                },
                3.2f
            );
            i.Size = 1.1f;
        }

        protected override void Opened()
        {
            Fx.Confetti(transform.TransformPoint(new Vector3(0, 3.4f, 1.6f)), 40, 6);
            Sfx.Play("cat_meow", transform.position + Vector3.up * 2, 0.9f);
        }
    }
}
