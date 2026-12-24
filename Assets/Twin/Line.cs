using UnityEngine;
using System.Collections.Generic;
using static Workshop.CncLogic;

namespace Workshop
{
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class Line : MonoBehaviour
    {
        public CncFeed feed;
        public RobotArm loader, unloader;
        public Transform cart, table, carriage, ram, spindle, part, inRolls, outRolls;
        public Transform[] queue;
        public GameObject billet, flange;
        public Renderer signal, limit;
        public Material green, red, amber, off;
        public TextMesh toolNumber;
        readonly List<Mesh> combined = new();

        readonly CncLogic cnc = new();
        ICncSource source;

        void Awake() => WorkshopGeometry.Combine(this,combined);

        void OnDestroy()
        {
            foreach(var mesh in combined) Destroy(mesh);
        }

        public const float Duration = 27;
        public float Seconds { get; private set; }
        public int Count { get; private set; }
        public int Speed { get; private set; } = 1;
        public bool Paused { get; private set; }
        public ICncSource Source
        {
            get => source ?? feed;
            set => source = value;
        }
        public bool Manual => Source == Controls;
        public bool Projection { get; private set; }
        public ManualCnc Controls { get; } = new();
        public int Stage { get; private set; }
        public static readonly string[] Stages = { "Подача", "Загрузка", "Обработка", "Выгрузка", "Отвод", "На склад" };
        public static readonly float[] StartTimes = { 0, 2, 7.5f, 13, 18.5f, 21, Duration };
        public float Progress => Mathf.InverseLerp(StartTimes[Stage], StartTimes[Stage+1], Seconds);
        public void Toggle() => Paused = !Paused;
        public void SetSpeed(int value) => Speed = Mathf.Clamp(value, 1, 4);
        public void SetProjection(bool value) => Projection = value;
        public void SetManual(bool value) => Source = value ? Controls : feed;
        public void ResetCycle() { Seconds = 0; pending = 0; Count = 0; Paused = false; Projection = false; }

        static readonly Vector3 input = new(-3.82f,.84f,0);
        static readonly Vector3 output = new(3.82f,.84f,0);
        static readonly Vector3 dock = new(3.82f,.84f,-3.1f);
        static readonly Vector3 store = new(-3.82f,.84f,-3.1f);
        static Vector3 Raised(Vector3 p) => new(p.x,1.8f,p.z);

        // Путь рассчитываем интегрированием скорости с плавным разгоном и торможением.
        // В середине пути скорость постоянна, без пика, который даёт SmoothStep на всём отрезке.
        static float TravelFraction(float t, float start, float end)
        {
            const float edge = .14f;
            float u = Mathf.InverseLerp(start,end,t);
            float d = Mathf.Min(u,1-u);
            float f = d / edge;
            float distance = d < edge ? edge*f*f*f*(1-.5f*f) : d-.5f*edge;
            float progress = distance / (1-edge);
            return u < .5f ? progress : 1-progress;
        }

        // Пока захват удерживает деталь, они движутся по одной траектории. На обоих концах пути скорость равна нулю.
        static Vector3 Transfer(RobotArm arm, Vector3 from, Vector3 to, float t, bool unload)
        {
            Vector3 high = Raised(from), end = Raised(to);
            Vector3 rest = unload ? end : high;
            Vector3 Travel(float u) => Vector3.Lerp(high, end, u) + Vector3.forward * (.22f * Mathf.Sin(Mathf.PI*u));
            Vector3 hand;
            if (t < 0) hand = unload ? Travel(1-Ramp(t,-1,0)) : rest;
            else if (t < .67f) hand = Vector3.Lerp(high,from,Ramp(t,0,.67f));
            else if (t < 1.65f) hand = Vector3.Lerp(from,high,Ramp(t,.96f,1.65f));
            else if (t < 3.26f) hand = Travel(Ramp(t,1.65f,3.26f));
            else if (t < 4.18f) hand = Vector3.Lerp(end,to,Ramp(t,3.26f,3.93f));
            else if (t < 4.8f) hand = Vector3.Lerp(to,end,Ramp(t,4.18f,4.8f));
            else hand = unload ? rest : Travel(1-Ramp(t,4.8f,5.75f));
            arm.Pose(hand, Ramp(t,.67f,.96f)-Ramp(t,3.93f,4.18f));
            return t < .96f ? from : t < 3.93f ? hand : to;
        }

        float pending;
        void Update()
        {
            float elapsed = Projection ? Time.deltaTime : 0;
            if (!Projection && !Paused)
            {
                // Если кадр затянулся, распределяем задержку по следующим кадрам без потери модельного времени.
                float dt = Time.deltaTime;
                float budget = 1.4f * Mathf.Max(.001f, Time.smoothDeltaTime) * Speed;
                float step = Mathf.Min(dt * Speed + Mathf.Min(pending, dt * Speed * .1f), budget);
                pending = Mathf.Max(0, pending + (dt * Speed - step));
                Seconds += step;
                elapsed = step;
                while (Seconds >= Duration) { Seconds -= Duration; Count++; }
            }
            Draw(Source.Data, elapsed);
        }

        float lastAdvance = -1, lastTake = -1;
        int? lastTool;
        bool firstDraw = true;

        static void Roll(Transform group, float distance)
        {
            Quaternion spin = Quaternion.Euler(0,0,-90) * Quaternion.AngleAxis(-distance/.054f*Mathf.Rad2Deg,Vector3.up);
            for(int i=0;i<group.childCount;i++) group.GetChild(i).localRotation = spin;
        }

        public void Draw(Machine data, float elapsed = 0)
        {
            float t = Seconds;
            Stage = 0;
            while (Stage+1 < Stages.Length && t >= StartTimes[Stage+1]) Stage++;
            cnc.Evaluate(data, Projection, t, elapsed);
            var warning = cnc.LimitExceeded ? amber : off;
            var status = cnc.Running switch { true => green, false => red, null => off };
            if(limit.sharedMaterial != warning) limit.sharedMaterial = warning;
            if(signal.sharedMaterial != status) signal.sharedMaterial = status;
            if(firstDraw || lastTool != cnc.Tool)
            {
                lastTool = cnc.Tool;
                toolNumber.text = lastTool.HasValue ? $"T{lastTool:00}" : "T--";
                firstDraw = false;
            }

            var seat = cnc.TablePosition;
            table.SetPositionAndRotation(seat,cnc.TableRotation);
            carriage.position = cnc.CarriagePosition;
            spindle.localRotation = Quaternion.Euler(0,cnc.SpindleAngle,0);
            part.rotation = cnc.PartRotation;
            float advance = TravelFraction(t,0,2);
            float take = TravelFraction(t,18.5f,21);
            // В обоих направлениях тележка движется по одному закону в течение 4,4 с. На остановке оставляем время для передачи детали.
            cart.position = Vector3.Lerp(store,dock,TravelFraction(t,.2f,4.6f)-TravelFraction(t,21,25.4f)) - Vector3.up*.84f;
            if(advance != lastAdvance)
            {
                for(int i=0;i<queue.Length;i++)
                    queue[i].position = input + Vector3.forward * (i+2-advance);
                Roll(inRolls,advance);
                lastAdvance = advance;
            }
            if(take != lastTake)
            {
                Roll(outRolls,3.1f*take);
                lastTake = take;
            }

            if (Projection)
            {
                loader.Pose(Raised(input),0);
                unloader.Pose(Raised(output),0);
                part.position = seat;
            }
            else
            {
                var load = Transfer(loader,input,seat,t-2,false);
                var unload = Transfer(unloader,seat,output,t-13,true);
                part.position = t < 2 ? input + Vector3.forward*(1-advance) :
                    t < 13 ? load : t < 18.5f ? unload :
                    t < 21 ? Vector3.Lerp(output,dock,take) :
                    cart.position + Vector3.up*.84f + Vector3.left*(2.14f*TravelFraction(t,25.4f,26.95f));
            }
            float extension = 1.65f-carriage.position.z;
            ram.position = carriage.position + new Vector3(0,.53f,extension*.5f);
            ram.localScale = new Vector3(.48f,.51f,extension);
            bool done = Projection || t >= 10.6f;
            if(billet.activeSelf == done) billet.SetActive(!done);
            if(flange.activeSelf != done) flange.SetActive(done);
        }

        public Vector3 TableOffset => cnc.TableOffset;
    }
}
