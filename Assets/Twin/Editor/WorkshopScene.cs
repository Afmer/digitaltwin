using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using static Workshop.Kit;

namespace Workshop
{
    /// <summary>
    /// Собирает участок в редакторе и сохраняет оборудование вместе со ссылками на компоненты.
    /// При нажатии Play Unity загружает готовую сцену без повторного вызова генератора.
    /// </summary>
    public static class WorkshopScene
    {
        const string Path = "Assets/Scenes/Workshop.unity";

        /// <summary>По команде меню строит участок под свободным именем, чтобы сохранить предыдущую версию сцены.</summary>
        [MenuItem("Workshop/Создать копию участка")]
        public static void Copy() => Build(AssetDatabase.GenerateUniqueAssetPath(Path));

        /// <summary>Создаёт пустую сцену, собирает оборудование, подключает пульт и выставляет станок по локальному снимку.</summary>
        /// <param name="path">Путь сохранения сцены в проекте. Для основной сцены также обновляется список сцен сборки.</param>
        public static void Build(string path)
        {
            if (EditorApplication.isPlaying || EditorSceneManager.GetActiveScene().isDirty)
                throw new System.InvalidOperationException("Сначала выйдите из Play и сохраните текущую сцену.");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = Group(null,"Участок 01",Vector3.zero);
            var camera = Group(null,"Main Camera",Vector3.zero).gameObject.AddComponent<Camera>();
            camera.tag="MainCamera";
            camera.clearFlags=CameraClearFlags.SolidColor;
            camera.backgroundColor=Hex("73879A");
            camera.nearClipPlane=.04f;
            camera.farClipPlane=65;
            camera.gameObject.AddComponent<AudioListener>();
            var cameraData=camera.GetUniversalAdditionalCameraData();
            cameraData.renderPostProcessing=true;
            cameraData.antialiasing=AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            cameraData.antialiasingQuality=AntialiasingQuality.High;
            SetLight();
            Prepare();
            var feed=root.gameObject.AddComponent<CncFeed>();
            feed.snapshot=AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Twin/Telemetry/Snapshot.json");
            if(!CncFeed.TryParse(feed.snapshot.text,out var machine)) throw new System.FormatException("Snapshot");
            var line=root.gameObject.AddComponent<Line>();
            line.feed=feed;
            Hall.Build(root,line);
            Mill.Build(root,line);
            var arms=Group(root,"03 · Манипуляторы",Vector3.zero);
            line.loader=ArmBuilder.Build(arms,-1);
            line.unloader=ArmBuilder.Build(arms,1);
            var transport=Group(root,"04 · Транспорт",Vector3.zero);
            line.inRolls=TransportBuilder.Conveyor(transport,-1).Find("Rollers");
            line.outRolls=TransportBuilder.Conveyor(transport,1).Find("Rollers");
            line.cart=TransportBuilder.Cart(transport,line);
            Mill.Parts(root,line);
            line.Draw(machine);
            var observer=camera.gameObject.AddComponent<Observer>();
            observer.line=line;
            observer.Select(0);
            var hud=root.gameObject.AddComponent<Dashboard>();
            hud.observer=observer;
            hud.medium=Kit.Font;
            hud.regular=AssetDatabase.LoadAssetAtPath<Font>("Assets/Twin/Fonts/Roboto-Regular.ttf");
            AssetDatabase.SaveAssets();
            if(!EditorSceneManager.SaveScene(scene,path)) throw new System.IO.IOException(path);
            if(path==Path)
                EditorBuildSettings.scenes=new[] { new EditorBuildSettingsScene(Path,true),
                    new EditorBuildSettingsScene("Assets/Scenes/SampleScene.unity",false) };
            SceneView.lastActiveSceneView?.LookAt(new Vector3(0,1,0),camera.transform.rotation,8,true,true);
        }

        /// <summary>Настраивает фоновое освещение, направленный свет, подсветку станка и пробу отражений для металла.</summary>
        static void SetLight()
        {
            RenderSettings.ambientMode=AmbientMode.Trilight;
            RenderSettings.ambientSkyColor=Hex("D7E8FC");
            RenderSettings.ambientEquatorColor=Hex("A7B9CF");
            RenderSettings.ambientGroundColor=Hex("6C7D90");
            var rig=Group(null,"Свет",Vector3.zero);
            var sun=Group(rig,"Дневной свет",new Vector3(0,7,0)).gameObject.AddComponent<Light>();
            sun.type=LightType.Directional;
            sun.transform.rotation=Quaternion.Euler(53,38,0);
            sun.color=Hex("FFF3E2");
            sun.intensity=1.65f;
            sun.shadows=LightShadows.Soft;
            sun.shadowStrength=.78f;
            sun.shadowBias=.045f;
            sun.shadowNormalBias=.28f;
            RenderSettings.sun=sun;
            var fill=Group(rig,"Подсветка станка",new Vector3(0,2.77f,.35f)).gameObject.AddComponent<Light>();
            fill.type=LightType.Point;
            fill.intensity=2.3f;
            fill.range=3.6f;
            fill.color=Hex("AFEFFF");
            var probe=Group(rig,"Отражения",new Vector3(0,2,-2.1f)).gameObject.AddComponent<ReflectionProbe>();
            probe.mode=ReflectionProbeMode.Realtime;
            probe.refreshMode=ReflectionProbeRefreshMode.OnAwake;
            probe.size=new Vector3(22,10,19);
            probe.resolution=128;
            probe.backgroundColor=Hex("C1D5E4");
            probe.clearFlags=ReflectionProbeClearFlags.SolidColor;
            probe.boxProjection=true;
        }
    }
}
