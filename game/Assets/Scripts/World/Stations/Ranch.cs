using UnityEngine;

namespace BigTangle
{
    /// <summary>Where the armadillos live until they get a job. The animals themselves belong to Dillos.</summary>
    public sealed class Ranch : Station
    {
        protected override void Start()
        {
            base.Start();
            var i = Interactable.On(
                gameObject,
                new Vector3(0, 1.15f, 2.7f),
                () =>
                    !Place.Open ? null
                    : Dillos.I && Dillos.I.Working > 0 ? "See the armadillos"
                    : "Hire an armadillo",
                () =>
                {
                    Sfx.Play("armadillo_pop", transform.position + Vector3.up, 0.7f);
                    Ui.Open(Panel.Ranch);
                },
                3.4f
            );
            i.Size = 1.2f;
        }

        protected override void Opened()
        {
            Fx.Confetti(transform.TransformPoint(new Vector3(0, 3f, 2.3f)), 40, 6);
            Sfx.Play("armadillo_pop", transform.position + Vector3.up * 2, 0.9f);
        }
    }
}
