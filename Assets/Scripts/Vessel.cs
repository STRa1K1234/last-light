using UnityEngine;

namespace LastLight
{
    public enum Cargo { People, Fuel, Parts }

    public sealed class Vessel : MonoBehaviour
    {
        public Cargo Cargo { get; private set; }
        public bool Guided { get; private set; }
        public Vector2 Position => new Vector2(transform.position.x, transform.position.z);
        public float Radius => Cargo == Cargo.Fuel ? .55f : .4f;
        private HarborGame game;
        private Vector2 heading;
        private float speed;
        private float turnSpeed;

        public void Setup(HarborGame owner, Cargo cargo, Vector2 position)
        {
            game = owner;
            Cargo = cargo;
            heading = (HarborGame.Port - position).normalized;
            speed = cargo == Cargo.People ? 1.55f : cargo == Cargo.Fuel ? .95f : 1.2f;
            turnSpeed = cargo == Cargo.Fuel ? 40 : 85;
            transform.position = new Vector3(position.x, .3f, position.y);
            Color color = cargo == Cargo.People ? new Color(.3f,.85f,1) : cargo == Cargo.Fuel ? new Color(1,.7f,.2f) : new Color(.45f,1,.6f);
            Visuals.Box("Hull", transform, Vector3.zero, new Vector3(.65f,.35f,1.3f), color);
            Visuals.Box("Cabin", transform, new Vector3(0,.3f,-.15f), new Vector3(.4f,.3f,.4f), Color.white);
            var bow = Visuals.Box("Bow", transform, new Vector3(0,0,.6f), new Vector3(.4f,.25f,.4f), color);
            bow.transform.localRotation = Quaternion.Euler(0,45,0);
            if (cargo == Cargo.Fuel) transform.localScale = new Vector3(1.2f,1,1.3f);
        }

        public void Tick(float dt)
        {
            Guided = game.InBeam(Position);
            if (Guided)
            {
                Vector2 desired = game.Aim - Position;
                if (desired.sqrMagnitude > .5f)
                {
                    Vector3 next = Vector3.RotateTowards(new Vector3(heading.x,0,heading.y), new Vector3(desired.x,0,desired.y).normalized, turnSpeed * Mathf.Deg2Rad * dt, 0);
                    heading = new Vector2(next.x,next.z);
                }
            }
            Vector2 drift = game.Night > 1 ? new Vector2(Mathf.Sin(game.Elapsed * .3f), .3f) * .12f * (game.Night - 1) : Vector2.zero;
            Vector2 p = Position + (heading * speed + drift) * dt;
            transform.position = new Vector3(p.x,.3f,p.y);
            transform.rotation = Quaternion.LookRotation(new Vector3(heading.x,0,heading.y));
            if (Vector2.Distance(p, HarborGame.Port) < 1.35f) game.Rescue(this);
            else if (Mathf.Abs(p.x) > 20 || Mathf.Abs(p.y) > 13) game.Lose(this,"Корабль покинул район");
            else if (game.HitsRock(p,Radius)) game.Lose(this,"Корабль разбился о скалы");
        }
    }
}
