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
        public const float DockRollRadius = .049f;
        public const float BlankRadius = .625f;
        public const float FeedPitch = 2 * BlankRadius + .2f;
        const float Arrival = 24.6f;
        public static readonly string[] Stages = { "Подача", "Загрузка", "Обработка", "Выгрузка", "Отвод", "На склад" };
        public static readonly float[] StartTimes = { 0, 2, 7.5f, 13, 18.5f, 21, Duration };

        public CncFeed feed;
        public RobotArm loader, unloader;
        public Transform cart, table, carriage, ram, spindle, part, inRolls, outRolls;
        public Transform bridge, pusher, dockRolls;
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
        Axes serverPose;
        float pending;
        float lastAdvance = -1, lastTake = -1, lastDeliveryTime = -1;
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
        /// <summary>Красный сигнал из JSON блокирует движение независимо от ручной паузы.</summary>
        public bool StoppedByCnc => !Manual && Source?.Data?.Running == false;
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
            // Каждый ответ сервера — новый снимок. На красный удерживаем оси,
            // но продолжаем показывать актуальные сигналы и номер инструмента.
            if(!Manual && (serverPose == null || data?.Running == true))
                serverPose = data?.axes;
            cnc.Evaluate(data, Manual ? data?.axes : serverPose, Projection, t, elapsed);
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
            float advance = FeedPitch * TravelFraction(t,0,2);
            float take = TravelFraction(t,18.5f,21);
            // После стыковки оставляем время для выдвижения мостика и передачи фланца.
            cart.position = Vector3.Lerp(store,dock,TravelFraction(t,.2f,4.6f)-TravelFraction(t,21,Arrival)) - Vector3.up*.84f;
            float delivery = UnloadCart(Projection ? 0 : t);
            if(advance != lastAdvance)
            {
                for(int i=0;i<queue.Length;i++)
                    queue[i].position = input + Vector3.forward * ((i+2)*FeedPitch-advance);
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
                part.position = t < 2 ? input + Vector3.forward*(FeedPitch-advance) :
                    t < 13 ? load : t < 18.5f ? unload :
                    t < 21 ? Vector3.Lerp(output,dock,take) :
                    cart.position + Vector3.up*.84f + Vector3.left*delivery;
            }
            float extension = 1.65f-carriage.position.z;
            ram.position = carriage.position + new Vector3(0,.53f,extension*.5f);
            ram.localScale = new Vector3(.48f,.51f,extension);
            bool done = Projection || t >= 10.6f;
            if(billet.activeSelf == done) billet.SetActive(!done);
            if(flange.activeSelf != done) flange.SetActive(done);
        }

        /// <summary>Возвращает точку над местом захвата или укладки на высоте переноса детали.</summary>
        static Vector3 Raised(Vector3 p) => new(p.x,1.62f,p.z);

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
            // Сначала выходим из проёма вперёд, затем обходим стойки и пульт по стороне прохода.
            // Для загрузки проходим тот же путь в обратном направлении.
            Vector3 Travel(float u)
            {
                var seat = unload ? high : end;
                float phase = unload ? u : 1-u;
                const float aisle = -.4f;
                float x = Mathf.Lerp(seat.x,rest.x,Ramp(phase,.18f,1));
                // За стойкой смещаем деталь от плеча робота. Привязка к X сохраняет
                // просвет при любом положении стола, даже если длина пути меняется.
                float z = Mathf.Lerp(seat.z,aisle,Ramp(phase,0,.4f))
                        + (rest.z-aisle)*Ramp(Mathf.Abs(x),1.55f,2.65f);
                return new Vector3(x,seat.y,z);
            }
            Vector3 hand;
            if (t < 0) hand = unload ? Travel(1-Mathf.InverseLerp(-1,0,t)) : rest;
            else if (t < .67f) hand = Vector3.Lerp(high,from,Ramp(t,0,.67f));
            else if (t < 1.65f) hand = Vector3.Lerp(from,high,Ramp(t,.96f,1.65f));
            else if (t < 3.26f) hand = Travel(Mathf.InverseLerp(1.65f,3.26f,t));
            else if (t < 4.18f) hand = Vector3.Lerp(end,to,Ramp(t,3.26f,3.93f));
            else if (t < 4.8f) hand = Vector3.Lerp(to,end,Ramp(t,4.18f,4.8f));
            else hand = unload ? rest : Travel(1-Mathf.InverseLerp(4.8f,5.75f,t));
            arm.Pose(hand, Ramp(t,.67f,.96f)-Ramp(t,3.93f,4.18f));
            return t < .96f ? from : t < 3.93f ? hand : to;
        }

        /// <summary>Переводит путь детали в метрах в угол поворота всех роликов группы по формуле «путь / радиус».</summary>
        static void Roll(Transform group, float distance)
        {
            Quaternion spin = Quaternion.Euler(0,0,-90) * Quaternion.AngleAxis(-distance/.054f*Mathf.Rad2Deg,Vector3.up);
            for(int i=0;i<group.childCount;i++) group.GetChild(i).localRotation = spin;
        }

        /// <summary>
        /// После остановки AGV выдвигает мостик и толкает фланец до приёмных роликов.
        /// Возвращает путь фланца в метрах от центра тележки. Обратный ход механизмов не тянет деталь назад.
        /// </summary>
        float UnloadCart(float t)
        {
            const float transferStart = 25f;
            const float home = Duration - .05f;
            // За семь оборотов ролики уводят фланец под кожух и возвращают метки в исходное положение.
            float turns = 7 * TravelFraction(t,transferStart,26.85f);
            float distance = turns * (2 * Mathf.PI * DockRollRadius);
            t = Mathf.Max(t, Arrival);
            if (t == lastDeliveryTime) return distance;
            lastDeliveryTime = t;

            // В ранее созданных копиях участка нет подвижных узлов разгрузки.
            if (!bridge || !pusher || !dockRolls) return distance;
            float extension = Ramp(t,Arrival,transferStart) - Ramp(t,26.3f,home);
            bridge.localScale = new Vector3(Mathf.Lerp(.02f,1,extension),1,1);
            float stroke = Mathf.Min(distance,1.28f) * (1 - Ramp(t,26.15f,home));
            pusher.localPosition = Vector3.left * stroke;
            var spin = Quaternion.AngleAxis(turns * 360,Vector3.forward);
            for (int i = 0; i < dockRolls.childCount; i++) dockRolls.GetChild(i).localRotation = spin;
            return distance;
        }

        /// <summary>При запуске объединяет сетки неподвижных частей каждого узла для совместной отрисовки.</summary>
        void Awake() => WorkshopGeometry.Combine(this,combined);

        /// <summary>
        /// Продвигает модельное время и засчитывает завершённые доставки.
        /// Даже при остановленном цикле передаёт в сцену свежие показания выбранного источника.
        /// </summary>
        void Update()
        {
            bool stopped = StoppedByCnc;
            float elapsed = Projection && !stopped ? Time.deltaTime : 0;
            if (!Projection && !Paused && !stopped)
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
