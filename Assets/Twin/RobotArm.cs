using UnityEngine;

namespace Workshop
{
    /// <summary>Решает обратную задачу кинематики: по цели захвата определяет углы звеньев манипулятора.</summary>
    public sealed class RobotArm : MonoBehaviour
    {
        // Положения центров шарниров и длины звеньев заданы в сохранённой иерархии объектов.
        [HideInInspector] public Transform turret, shoulder, elbow, wrist, tool;
        [HideInInspector] public Transform leftJaw, rightJaw;
        Vector3 lastTarget;
        float lastClosure = -1;

        /// <summary>Поворачивает основание к цели, сгибает плечо и локоть и компенсирует их наклон запястьем.</summary>
        /// <param name="partBase">Точка основания детали в мировых координатах. Центр контакта расположен на 0,1 м выше.</param>
        /// <param name="closure">Степень закрытия губок: 0 — разведены, 1 — удерживают деталь.</param>
        public void Pose(Vector3 partBase, float closure)
        {
            if (lastTarget.Equals(partBase) && lastClosure == closure) return;
            lastTarget = partBase;
            lastClosure = closure;
            // Начало координат захвата находится в центре контакта с деталью, ниже оси наклона запястья.
            Vector3 target = transform.InverseTransformPoint(partBase + Vector3.up * .1f);
            float rise = target.y - tool.localPosition.y - shoulder.localPosition.y;
            float reach = Mathf.Sqrt(target.x * target.x + target.z * target.z);
            if (reach > .00001f)
                turret.localRotation = Quaternion.AngleAxis(Mathf.Atan2(target.x, target.z) * Mathf.Rad2Deg, Vector3.up);

            // Решаем задачу в плоскости YZ поворотного основания. Оба звена направлены вдоль своих локальных осей +Y.
            float a = elbow.localPosition.y;
            float b = wrist.localPosition.y;
            float d = Mathf.Clamp(Mathf.Sqrt(reach * reach + rise * rise), Mathf.Abs(a - b), a + b);
            float bend = Mathf.Acos(Mathf.Clamp((d * d - a * a - b * b) / (2f * a * b), -1f, 1f));
            // При положительном угле сгиба локоть находится выше линии от плеча до запястья.
            float lift = Mathf.Atan2(reach, rise) - Mathf.Atan2(b * Mathf.Sin(bend), a + b * Mathf.Cos(bend));
            shoulder.localRotation = Quaternion.AngleAxis(lift * Mathf.Rad2Deg, Vector3.right);
            elbow.localRotation = Quaternion.AngleAxis(bend * Mathf.Rad2Deg, Vector3.right);
            wrist.localRotation = Quaternion.AngleAxis(-(lift + bend) * Mathf.Rad2Deg, Vector3.right);
            tool.rotation = Quaternion.identity;

            // Начало локальных координат каждой губки лежит на внутренней поверхности её накладки.
            float gap = Mathf.Lerp(Line.BlankRadius + .075f, Line.BlankRadius, closure);
            leftJaw.localPosition = Vector3.left * gap;
            rightJaw.localPosition = Vector3.right * gap;
        }
    }
}
