using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;

namespace Workshop
{
    /// <summary>Управляет камерой участка, переключением видов и горячими клавишами оператора.</summary>
    [RequireComponent(typeof(Camera))]
    public sealed class Observer : MonoBehaviour
    {
        public const int Rail = 320, Header = 68, Bottom = 102;

        public Line line;
        float yaw, pitch, zoom;
        Vector3 eye;
        int previousFrameRate;

        public int View { get; private set; }
        public bool Clean { get; private set; }
        public bool EditingNumber { get; set; }
        public bool CloseUp { get; private set; }
        public Camera Lens { get; private set; }
        public Transform Worker { get; private set; }

        /// <summary>Масштабирует пульт размером 1200 × 800 так, чтобы он помещался в окно по обеим осям.</summary>
        public float Scale => Mathf.Min(Screen.height/800f,Screen.width/1200f);

        /// <summary>Для ручного пульта без приближения использует тот же ракурс, что и для обзора участка.</summary>
        int CameraView => View == 4 && !CloseUp ? 0 : View;

        /// <summary>Выбирает вкладку и соответствующий источник данных, завершает ввод числа и устанавливает начальный ракурс.</summary>
        /// <param name="view">Индекс вкладки: 0 — обзор, 1 — станок, 2 — тележка, 3 — обход, 4 — ручной пульт.</param>
        public void Select(int view)
        {
            line.SetManual(view == 4);
            EditingNumber = false;
            Lens = GetComponent<Camera>();
            View = view;
            Lens.orthographic = view != 3;
            SetCloseUp(view == 4 && line.Projection);
        }

        /// <summary>Настраивает исходные углы и масштаб вида. В ручной вкладке позволяет приблизить станок без смены источника.</summary>
        public void SetCloseUp(bool value)
        {
            Worker = null;
            CloseUp = value;
            int view = CameraView;
            zoom = 1;
            yaw = view switch { 0 => -21, 1 or 4 => -12, 2 => -28, _ => 0 };
            pitch = view switch { 0 => 32, 1 => 16, 2 => 31, 4 => 20, _ => 2 };
            eye = new Vector3(0,1.67f,-5.35f);
            Frame();
        }

        /// <summary>Показывает работницу с прохода, сохраняя источник показаний.</summary>
        public void FollowWorker(Transform worker,float angle,float elevation)
        {
            if(View==3) Select(0);
            Worker=worker;
            yaw=angle;
            pitch=elevation;
            zoom=1;
            Frame();
        }

        /// <summary>Начинает показ с общего вида и отключает ненужное копирование цвета сцены в отдельную текстуру.</summary>
        void Awake()
        {
            Select(0);
            // Материалы цеха не используют текстуру непрозрачных объектов сцены.
            Lens.GetUniversalAdditionalCameraData().requiresColorTexture = false;
        }

        /// <summary>Если ограничение кадров и вертикальная синхронизация отключены, выбирает частоту обновления экрана.</summary>
        void OnEnable()
        {
            previousFrameRate=Application.targetFrameRate;
            if(previousFrameRate < 0 && QualitySettings.vSyncCount == 0)
            {
                int refresh=Mathf.RoundToInt((float)Screen.currentResolution.refreshRateRatio.value);
                Application.targetFrameRate=refresh > 0 ? refresh : 60;
            }
        }

        /// <summary>После перемещения оборудования обрабатывает клавиатуру и мышь и обновляет камеру по текущей позиции цели.</summary>
        void LateUpdate()
        {
            if (!Application.isFocused) { Frame(); return; }
            var k = Keyboard.current;
            if(k != null && !EditingNumber)
            {
                if(k.tabKey.wasPressedThisFrame) Clean = !Clean;
                if(k.digit1Key.wasPressedThisFrame || k.escapeKey.wasPressedThisFrame) Select(0);
                if(k.digit2Key.wasPressedThisFrame) Select(1);
                if(k.digit3Key.wasPressedThisFrame) Select(2);
                if(k.digit4Key.wasPressedThisFrame) Select(3);
                if(k.digit5Key.wasPressedThisFrame) Select(4);
                if(k.spaceKey.wasPressedThisFrame && !line.Projection) line.Toggle();
                if(k.rKey.wasPressedThisFrame && !line.Manual) line.feed.Refresh();
                if(View == 3)
                {
                    var move = new Vector3((k.dKey.isPressed?1:0)-(k.aKey.isPressed?1:0),0,
                        (k.wKey.isPressed?1:0)-(k.sKey.isPressed?1:0));
                    var step = Quaternion.Euler(0,yaw,0) * move.normalized * (Time.unscaledDeltaTime*2.7f);
                    eye.x = Mathf.Clamp(eye.x+step.x,-7.8f,7.8f);
                    eye.z = Mathf.Clamp(eye.z+step.z,-6.8f,-4.12f);
                }
            }
            var mouse = Mouse.current;
            if(mouse != null && Lens.pixelRect.Contains(mouse.position.ReadValue()))
            {
                if(mouse.rightButton.isPressed)
                {
                    var delta = mouse.delta.ReadValue()*.17f;
                    yaw += delta.x;
                    if(View != 3) yaw = Mathf.Clamp(yaw,-62,62);
                    pitch = Mathf.Clamp(pitch-delta.y,View==3?-50:8,72);
                }
                zoom = Mathf.Clamp(zoom*Mathf.Exp(-mouse.scroll.ReadValue().y*.0008f),.47f,1.38f);
            }
            Frame();
        }

        /// <summary>Возвращает ограничение частоты кадров, действовавшее до включения камеры.</summary>
        void OnDisable() => Application.targetFrameRate=previousFrameRate;

        /// <summary>Отводит место под пульт и размещает камеру относительно цели или в точке наблюдателя при обходе.</summary>
        void Frame()
        {
            if(Application.isPlaying && Screen.height > 0 && Screen.width > 0)
            {
                var viewport = Clean ? new Rect(0,0,1,1) : new Rect(0,Bottom*Scale/Screen.height,
                    1-Rail*Scale/Screen.width,1-(Header+Bottom)*Scale/Screen.height);
                if(Lens.rect != viewport) Lens.rect=viewport;
            }
            var rot = Quaternion.Euler(pitch,yaw,0);
            if(Worker)
            {
                Lens.orthographicSize=Mathf.Max(1.19f,1.42f/Lens.aspect)*zoom;
                transform.SetPositionAndRotation(Worker.position+Vector3.up*.965f-rot*Vector3.forward*5.2f,rot);
                return;
            }
            if(View == 3)
            {
                Lens.fieldOfView = 62*zoom;
                transform.SetPositionAndRotation(eye,rot);
                return;
            }
            var target = CameraView switch
            {
                1 => new Vector3(0,1.84f,.22f),
                2 => line.cart.position + Vector3.up*.62f,
                4 => new Vector3(0,1.97f,.18f),
                _ => new Vector3(-.25f,1.12f,-.5f)
            };
            float span = CameraView switch { 1=>2.38f, 2=>1.77f, 4=>2.3f, _=>4.26f };
            float width = CameraView switch { 1=>3.5f, 2=>2.56f, 4=>2.45f, _=>7.75f };
            Lens.orthographicSize = Mathf.Max(span,width/Lens.aspect)*zoom;
            transform.SetPositionAndRotation(target-rot*Vector3.forward*18,rot);
        }
    }
}
