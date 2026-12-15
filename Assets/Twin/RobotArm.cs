using UnityEngine;

namespace Workshop
{
    public sealed class RobotArm : MonoBehaviour
    {
        // Joint origins and link lengths are stored in the serialized hierarchy.
        [HideInInspector] public Transform turret, shoulder, elbow, wrist, tool;
        [HideInInspector] public Transform leftJaw, rightJaw;
        Vector3 lastTarget;
        float lastClosure = -1;

        public void Pose(Vector3 partBase, float closure)
        {
            if (lastTarget.Equals(partBase) && lastClosure == closure) return;
            lastTarget = partBase;
            lastClosure = closure;
            // The tool origin is the centre of contact, below the wrist pitch axis.
            Vector3 target = transform.InverseTransformPoint(partBase + Vector3.up * .1f);
            float rise = target.y - tool.localPosition.y - shoulder.localPosition.y;
            float reach = Mathf.Sqrt(target.x * target.x + target.z * target.z);
            if (reach > .00001f)
                turret.localRotation = Quaternion.AngleAxis(Mathf.Atan2(target.x, target.z) * Mathf.Rad2Deg, Vector3.up);

            // Solve in the turret's YZ plane. Both castings extend along local +Y.
            float a = elbow.localPosition.y;
            float b = wrist.localPosition.y;
            float d = Mathf.Clamp(Mathf.Sqrt(reach * reach + rise * rise), Mathf.Abs(a - b), a + b);
            float bend = Mathf.Acos(Mathf.Clamp((d * d - a * a - b * b) / (2f * a * b), -1f, 1f));
            // Positive bend puts the elbow on the upper side of the shoulder-to-wrist line.
            float lift = Mathf.Atan2(reach, rise) - Mathf.Atan2(b * Mathf.Sin(bend), a + b * Mathf.Cos(bend));
            shoulder.localRotation = Quaternion.AngleAxis(lift * Mathf.Rad2Deg, Vector3.right);
            elbow.localRotation = Quaternion.AngleAxis(bend * Mathf.Rad2Deg, Vector3.right);
            wrist.localRotation = Quaternion.AngleAxis(-(lift + bend) * Mathf.Rad2Deg, Vector3.right);
            tool.rotation = Quaternion.identity;

            // Each jaw's local origin lies on its inner pad face.
            float gap = Mathf.Lerp(.4f, .31f, closure);
            leftJaw.localPosition = Vector3.left * gap;
            rightJaw.localPosition = Vector3.right * gap;
        }
    }
}
