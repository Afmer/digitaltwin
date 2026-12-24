using UnityEngine;

namespace Workshop
{
    /// <summary>
    /// Рассчитывает положение узлов ЧПУ, угол шпинделя и сигналы по показаниям станка.
    /// Для ручного ввода и серверных данных использует одни и те же формулы.
    /// </summary>
    internal sealed class CncLogic
    {
        public Vector3 TablePosition { get; private set; }
        public Vector3 TableOffset { get; private set; }
        public Quaternion TableRotation { get; private set; }
        public Quaternion PartRotation { get; private set; }
        public Vector3 CarriagePosition { get; private set; }
        public float SpindleAngle { get; private set; }
        public int? Tool { get; private set; }
        public bool? Running { get; private set; }
        public bool LimitExceeded { get; private set; }

        /// <summary>Обновляет состояние станка для текущего кадра. Результат читает <see cref="Line.Draw"/>.</summary>
        /// <param name="data">Снимок осей, оборотов, инструмента и статуса станка.</param>
        /// <param name="pose">Оси для расчёта движения. При остановке линии сохраняют последнюю позу.</param>
        /// <param name="projection">При прямой проекции оси задают позу сразу, в цикле подвод согласован с роботами.</param>
        /// <param name="t">Время от начала цикла в секундах. Определяет наклон стола и подвод инструмента.</param>
        /// <param name="elapsed">Приращение времени в секундах для расчёта поворота шпинделя за кадр.</param>
        public void Evaluate(Machine data, Axes pose, bool projection, float t, float elapsed)
        {
            var a = data?.axes;
            LimitExceeded = a != null && (a.x.OutOfRange || a.y.OutOfRange || a.z.OutOfRange || a.a.OutOfRange || a.c.OutOfRange);
            Running = data?.Running;
            Tool = data?.tool_changer.current_tool;
            float x = (pose?.x.Normalized ?? .5f) - .5f;
            float y = (pose?.y.Normalized ?? .5f) - .5f;
            float z = pose?.z.Normalized ?? 1;
            float turn = pose?.c.Angle ?? 0;
            float tilt = Mathf.Clamp(pose?.a.Angle ?? 0,-25,25);
            // Один оборот в минуту соответствует 360 / 60 = 6 градусам в секунду.
            SpindleAngle = (SpindleAngle + elapsed * 6 * (data?.spindle.speed ?? 0)) % 360;

            // В цикле оба робота должны доставать до стола. Наклоняем его после отвода захвата.
            float tiltFactor = projection ? 1 : Ramp(t,6.8f,7.55f)-Ramp(t,12,13);
            float pitch = tilt * tiltFactor;
            // Приподнимаем центр на вертикальную составляющую радиуса, чтобы край диска не уходил в станину.
            float lift = .8f*Mathf.Abs(Mathf.Sin(pitch*Mathf.Deg2Rad));
            TableOffset = projection ? new Vector3(1.16f*x,lift,.68f*y) : new Vector3(.8f*x,lift,.6f*y);
            TablePosition = new Vector3(0,1.02f,projection ? .32f : .1f) + TableOffset;
            TableRotation = Quaternion.Euler(pitch,turn,0);

            if (projection)
            {
                CarriagePosition = new Vector3(x*1.52f,1.34f+z*.91f,-.12f+y*.78f);
                PartRotation = TableRotation;
                return;
            }

            // В цикле каретка подводит инструмент к центру детали, затем отходит перед выгрузкой.
            float approach = Ramp(t,7.55f,8.35f)-Ramp(t,11.3f,12);
            float cut = Ramp(t,8.35f,8.95f)-Ramp(t,10.7f,11.3f);
            var parked = new Vector3(x*1.3f,1.9f+z*.34f,1.06f);
            float height = Mathf.Lerp(1.1f,.21f/(TableRotation*Vector3.up).y,cut);
            CarriagePosition = Vector3.Lerp(parked,TablePosition+Vector3.up*height,approach);
            PartRotation = Quaternion.Euler(pitch,turn*Ramp(t,6.8f,7.6f),0);
        }

        /// <summary>Плавно меняет долю движения от 0 до 1 между двумя моментами времени, сглаживая начало и конец.</summary>
        internal static float Ramp(float t, float start, float end) =>
            Mathf.SmoothStep(0,1,Mathf.InverseLerp(start,end,t));
    }
}
