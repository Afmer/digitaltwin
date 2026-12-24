using UnityEngine;
using System.Collections.Generic;
using static Workshop.CncLogic;

namespace Workshop
{
    /// <summary>
    /// Ведёт производственный цикл от подачи заготовки до доставки фланца на склад.
    /// По общему таймеру согласует движение роботов, рольгангов и тележки с работой станка.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class Line : MonoBehaviour
    {
        public const float Duration = 27;
        public static readonly string[] Stages = { "Подача", "Загрузка", "Обработка", "Выгрузка", "Отвод", "На склад" };
        public static readonly float[] StartTimes = { 0, 2, 7.5f, 13, 18.5f, 21, Duration };

        public CncFeed feed;
        public RobotArm loader, unloader;
        public Transform cart, table, carriage, ram, spindle, part, inRolls, outRolls;
        public Transform[] queue;
        public GameObject billet, flange;
        public Renderer signal, limit;
        public Material green, red, amber, off;
        public TextMesh toolNumber;

        static readonly Vector3 input = new(-3.82f,.84f,0);
        static readonly Vector3 output = new(3.82f,.84f,0);
        static readonly Vector3 dock = new(3.82f,.84f,-3.1f);
        static readonly Vector3 store = new(-3.82f,.84f,-3.1f);

        readonly List<Mesh> combined = new();
        readonly CncLogic cnc = new();
        ICncSource source;
        float pending;
        float lastAdvance = -1, lastTake = -1;
        int? lastTool;
        bool firstDraw = true;

        public float Seconds { get; private set; }
        public int Count { get; private set; }
        public int Speed { get; private set; } = 1;
        public bool Paused { get; private set; }

        /// <summary>Текущий источник показаний. Пока другой источник не выбран, используется опрос сервера.</summary>
        public ICncSource Source
        {
            get => source ?? feed;
            set => source = value;
        }

        /// <summary>Показывает, поступают ли данные с ручного пульта.</summary>
        public bool Manual => Source == Controls;
        public bool Projection { get; private set; }
        public ManualCnc Controls { get; } = new();
        public int Stage { get; private set; }

        /// <summary>Доля выполненной части текущего этапа от 0 до 1 для шкалы на пульте.</summary>
        public float Progress => Mathf.InverseLerp(StartTimes[Stage], StartTimes[Stage+1], Seconds);

        /// <summary>Смещение стола от центра хода в метрах. Пульт выводит компоненты X и Z как оси X и Y станка.</summary>
        public Vector3 TableOffset => cnc.TableOffset;

        /// <summary>Ставит цикл на паузу или продолжает его с того же момента. Опрос сервера идёт независимо.</summary>
        public void Toggle() => Paused = !Paused;

        /// <summary>Задаёт множитель модельного времени в пределах от 1 до 4.</summary>
        public void SetSpeed(int value) => Speed = Mathf.Clamp(value, 1, 4);

        /// <summary>Включает отдельный показ станка с остановкой таймера линии или возвращает к циклу.</summary>
        public void SetProjection(bool value) => Projection = value;

        /// <summary>Переключает показания между пультом и сервером, сохраняя режим и время цикла.</summary>
        public void SetManual(bool value) => Source = value ? Controls : feed;

        /// <summary>Начинает подачу заново, обнуляет счётчик склада и снимает паузу, сохраняя источник и скорость.</summary>
        public void ResetCycle() { Seconds = 0; pending = 0; Count = 0; Paused = false; Projection = false; }

        /// <summary>
        /// Определяет этап цикла, применяет расчёт ЧПУ к объектам сцены и размещает деталь
        /// на рольганге, в захвате, на столе или на тележке в зависимости от времени.
        /// </summary>
        /// <param name="data">Показания станка из выбранного источника или начального снимка сцены.</param>
        /// <param name="elapsed">Интервал вращения шпинделя в секундах. При построении сцены равен нулю.</param>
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

        /// <summary>Возвращает точку над местом захвата или укладки на высоте переноса детали.</summary>
        static Vector3 Raised(Vector3 p) => new(p.x,1.8f,p.z);

        /// <summary>
        /// Возвращает долю пути к моменту t: до старта — 0, после финиша — 1.
        /// Интегрирование скорости даёт плавный разгон и торможение при постоянной скорости в середине пути.
        /// </summary>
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

        /// <summary>Задаёт позу робота и возвращает положение детали при переносе между двумя точками.</summary>
        /// <param name="arm">Робот, выполняющий операцию.</param>
        /// <param name="from">Точка, где захват забирает деталь.</param>
        /// <param name="to">Точка, где захват отпускает деталь.</param>
        /// <param name="t">Секунды от начала операции робота, а не всего цикла.</param>
        /// <param name="unload">При выгрузке робот ждёт над выходным рольгангом, при загрузке — над входным.</param>
        static Vector3 Transfer(RobotArm arm, Vector3 from, Vector3 to, float t, bool unload)
        {
            Vector3 high = Raised(from), end = Raised(to);
            Vector3 rest = unload ? end : high;
            // По доле пути u находим точку на дуге между верхними положениями захвата.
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

        /// <summary>Переводит путь детали в метрах в угол поворота всех роликов группы по формуле «путь / радиус».</summary>
        static void Roll(Transform group, float distance)
        {
            Quaternion spin = Quaternion.Euler(0,0,-90) * Quaternion.AngleAxis(-distance/.054f*Mathf.Rad2Deg,Vector3.up);
            for(int i=0;i<group.childCount;i++) group.GetChild(i).localRotation = spin;
        }

        /// <summary>При запуске объединяет сетки неподвижных частей каждого узла для совместной отрисовки.</summary>
        void Awake() => WorkshopGeometry.Combine(this,combined);

        /// <summary>
        /// Продвигает модельное время и засчитывает завершённые доставки.
        /// Даже при остановленном цикле передаёт в сцену свежие показания выбранного источника.
        /// </summary>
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

        /// <summary>Освобождает временные сетки, созданные при запуске участка.</summary>
        void OnDestroy()
        {
            foreach(var mesh in combined) Destroy(mesh);
        }
    }
}
