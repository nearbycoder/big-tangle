using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;

namespace BigTangle.EditorTools
{
    /// <summary>
    /// All project settings and generated assets in one place. Nothing depends on what somebody once clicked in a window.
    /// Menu: Tools > Big Tangle > Set up. Command line: -executeMethod BigTangle.EditorTools.Setup.Run
    /// </summary>
    public static class Setup
    {
        public const string Company = "Nearbycoder",
            Product = "Big Tangle",
            Id = "com.nearbycoder.bigtangle",
            Version = "1.1.0";
        const string Dir = "Assets/Settings/",
            Main = "Assets/Main.unity";
        static readonly string[] Levels = { "Low", "Medium", "High" };

        [MenuItem("Tools/Big Tangle/Set up")]
        public static void Run()
        {
            Directory.CreateDirectory("Assets/Settings/Materials");
            Names();
            Screens();
            Phones();
            Pipeline();
            Sounds();
            Panel();
            Library();
            Scene();
            Icons();
            AssetDatabase.SaveAssets();
            Debug.Log("[Setup] done");
        }

        static void Names()
        {
            PlayerSettings.companyName = Company;
            PlayerSettings.productName = Product;
            PlayerSettings.bundleVersion = Version;
            foreach (var t in new[] { NamedBuildTarget.Standalone, NamedBuildTarget.Android, NamedBuildTarget.iOS })
                PlayerSettings.SetApplicationIdentifier(t, Id);
            PlayerSettings.SplashScreen.show = false;
            PlayerSettings.SplashScreen.showUnityLogo = false;
            PlayerSettings.SplashScreen.backgroundColor = new Color32(26, 15, 33, 255);
        }

        static void Screens()
        {
            PlayerSettings.defaultScreenWidth = 1600;
            PlayerSettings.defaultScreenHeight = 900;
            PlayerSettings.defaultWebScreenWidth = 1280;
            PlayerSettings.defaultWebScreenHeight = 720;
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.allowFullscreenSwitch = true;
            PlayerSettings.runInBackground = false;
            PlayerSettings.forceSingleInstance = true;
            PlayerSettings.macRetinaSupport = true;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToLandscapeLeft = PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.allowedAutorotateToPortrait = PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.gcIncremental = true;
            PlayerSettings.stripEngineCode = true;
            PlayerSettings.graphicsJobs = false;
            if (Directory.Exists("Assets/WebGLTemplates/Tangle"))
                PlayerSettings.WebGL.template = "PROJECT:Tangle";
        }

        static void Phones()
        {
            PlayerSettings.Android.bundleVersionCode = 2;
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.renderOutsideSafeArea = true;
            PlayerSettings.Android.startInFullscreen = true;
            PlayerSettings.iOS.buildNumber = "2";
            PlayerSettings.iOS.targetDevice = iOSTargetDevice.iPhoneAndiPad;
            PlayerSettings.iOS.requiresFullScreen = true;
            PlayerSettings.iOS.hideHomeButton = false;
            PlayerSettings.iOS.deferSystemGesturesMode = UnityEngine.iOS.SystemGestureDeferMode.All;
            PlayerSettings.statusBarHidden = true;
            PlayerSettings.accelerometerFrequency = 0;
            foreach (var t in new[] { NamedBuildTarget.Android, NamedBuildTarget.iOS, NamedBuildTarget.WebGL })
            {
                PlayerSettings.SetScriptingBackend(t, ScriptingImplementation.IL2CPP);
                PlayerSettings.SetManagedStrippingLevel(t, ManagedStrippingLevel.Medium);
            }
        }

        // ---- graphics -------------------------------------------------------------------------------------------------------------------
        static T Asset<T>(string path, System.Func<T> make)
            where T : Object
        {
            var a = AssetDatabase.LoadAssetAtPath<T>(path);
            if (a)
                return a;
            a = make();
            AssetDatabase.CreateAsset(a, path);
            return a;
        }

        static void Pipeline()
        {
            var data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(Dir + "Renderer.asset");
            if (!data)
            {
                data = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(data, Dir + "Renderer.asset");
                ResourceReloader.TryReloadAllNullIn(data, UniversalRenderPipelineAsset.packagePath);
            }
            data.postProcessData = AssetDatabase.LoadAssetAtPath<PostProcessData>(
                "Packages/com.unity.render-pipelines.universal/Runtime/Data/PostProcessData.asset"
            );
            data.renderingMode = RenderingMode.Forward;
            EditorUtility.SetDirty(data);
            var pipes = new UniversalRenderPipelineAsset[3];
            for (int q = 0; q < 3; q++)
            {
                var pipe = pipes[q] = Asset(Dir + "Pipeline" + Levels[q] + ".asset", () => UniversalRenderPipelineAsset.Create(data));
                pipe.supportsHDR = true;
                pipe.msaaSampleCount =
                    q == 2 ? 4
                    : q == 1 ? 2
                    : 1;
                pipe.supportsCameraDepthTexture = false;
                pipe.supportsCameraOpaqueTexture = false;
                pipe.renderScale = q == 0 ? 0.75f : 1;
                pipe.useSRPBatcher = true;
                pipe.mainLightShadowmapResolution =
                    q == 2 ? 4096
                    : q == 1 ? 2048
                    : 1024;
                pipe.maxAdditionalLightsCount =
                    q == 2 ? 8
                    : q == 1 ? 5
                    : 3;
                var so = new SerializedObject(pipe);
                void Set(string name, int v)
                {
                    var p = so.FindProperty(name);
                    if (p == null)
                    {
                        Debug.LogWarning("[Setup] no pipeline setting " + name);
                        return;
                    }
                    if (p.propertyType == SerializedPropertyType.Boolean)
                        p.boolValue = v != 0;
                    else
                        p.intValue = v;
                }
                Set("m_MainLightRenderingMode", 1);
                Set("m_MainLightShadowsSupported", 1);
                Set("m_AdditionalLightsRenderingMode", 1);
                Set("m_AdditionalLightShadowsSupported", 0);
                Set("m_SoftShadowsSupported", 1);
                Set("m_SoftShadowQuality", q == 2 ? 2 : 1);
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(pipe);
            }
            GraphicsSettings.defaultRenderPipeline = pipes[2];
            var qs = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset")[0]);
            var list = qs.FindProperty("m_QualitySettings");
            list.arraySize = 3;
            for (int q = 0; q < 3; q++)
            {
                var one = list.GetArrayElementAtIndex(q);
                one.FindPropertyRelative("name").stringValue = Levels[q];
                one.FindPropertyRelative("vSyncCount").intValue = 1;
                one.FindPropertyRelative("antiAliasing").intValue = 0;
                one.FindPropertyRelative("customRenderPipeline").objectReferenceValue = pipes[q];
                var not = one.FindPropertyRelative("excludedTargetPlatforms");
                if (not != null)
                    not.ClearArray();
            }
            qs.FindProperty("m_CurrentQuality").intValue = 2;
            var per = qs.FindProperty("m_PerPlatformDefaultQuality");
            if (per != null)
                for (int i = 0; i < per.arraySize; i++)
                {
                    var e = per.GetArrayElementAtIndex(i);
                    var n = e.FindPropertyRelative("first").stringValue;
                    e.FindPropertyRelative("second").intValue = n is "WebGL" or "Android" or "iPhone" ? 1 : 2;
                }
            qs.ApplyModifiedPropertiesWithoutUndo();
            Grade();
        }

        static void Grade()
        {
            const string path = Dir + "Look.asset";
            AssetDatabase.DeleteAsset(path);
            var p = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(p, path);
            T Add<T>()
                where T : VolumeComponent
            {
                var c = p.Add<T>(true);
                c.name = typeof(T).Name;
                AssetDatabase.AddObjectToAsset(c, p);
                c.SetAllOverridesTo(false);
                return c;
            }
            void On<T>(VolumeParameter<T> v, T to)
            {
                v.overrideState = true;
                v.value = to;
            }
            var sh = Add<ShadowsVolumeOverride>();
            On(sh.maxShadowDistance, 62f);
            On(sh.cascadeCount, 2);
            var b = Add<Bloom>();
            On(b.intensity, 0.62f);
            On(b.threshold, 1.02f);
            On(b.scatter, 0.64f);
            On(b.tint, new Color(1, 0.94f, 0.86f));
            var t = Add<Tonemapping>();
            On(t.mode, TonemappingMode.Neutral);
            var c2 = Add<ColorAdjustments>();
            On(c2.postExposure, 0.12f);
            On(c2.contrast, 9f);
            On(c2.saturation, 14f);
            var v = Add<Vignette>();
            On(v.intensity, 0.20f);
            On(v.smoothness, 0.55f);
            On(v.color, new Color(0.16f, 0.06f, 0.16f));
            var sm = Add<ShadowsMidtonesHighlights>();
            On(sm.shadows, new Vector4(0.98f, 0.96f, 1.08f, 0));
            On(sm.highlights, new Vector4(1.04f, 1.0f, 0.94f, 0));
            EditorUtility.SetDirty(p);
            AssetDatabase.SaveAssets();
        }

        static Material Mat(string name, string shader, System.Action<Material> tune = null)
        {
            var s = Shader.Find("Big Tangle/" + shader);
            if (!s)
            {
                Debug.LogError("[Setup] no shader " + shader);
                return null;
            }
            var m = Asset(Dir + "Materials/" + name + ".mat", () => new Material(s));
            m.shader = s;
            tune?.Invoke(m);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>Resources/Lib: every model by name and the materials.</summary>
        [MenuItem("Tools/Big Tangle/Rebuild library")]
        public static void Library()
        {
            var lib = Asset("Assets/Resources/Lib.asset", ScriptableObject.CreateInstance<Lib>);
            lib.prop = Mat("Prop", "Prop");
            lib.view = Mat("View", "Prop", m =>
            {
                m.SetFloat("_Squeeze", 0.86f);
                m.renderQueue = 2510; // after everything solid and the chalk on the twine, before dust and glow
            });
            lib.yarn = Mat("Yarn", "Yarn");
            lib.twine = Mat("Twine", "Twine");
            lib.strand = Mat("Strand", "Strand");
            lib.fray = Mat("Fray", "Fray");
            lib.chalk = Mat("Chalk", "Chalk");
            lib.loose = Mat("Loose", "Loose", m => m.enableInstancing = true);
            lib.clew = Mat("Clew", "Clew", m => m.enableInstancing = true);
            lib.fluff = Mat("Fluff", "Fluff");
            lib.puff = Mat("Puff", "Puff");
            lib.glow = Mat("Glow", "Glow", m =>
            {
                m.SetFloat("_Power", 2.2f);
            });
            lib.spark = Mat("Spark", "Glow", m =>
            {
                m.SetFloat("_Power", 5f);
                m.SetFloat("_Core", 3);
            });
            lib.silk = Mat("Silk", "Silk");
            lib.sky = Mat("Sky", "Sky");
            lib.ground = Mat("Ground", "Ground");
            lib.cone = Mat("Beacon", "Glow", m =>
            {
                m.SetFloat("_Power", 1.5f);
                m.SetFloat("_Test", 8);
            });
            lib.outline = null;
            lib.beam = Mat("Beam", "Cone");
            lib.wind = Mat("Wind", "Wind");
            lib.models.Clear();
            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { "Assets/Art/Models" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var g = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (g)
                    lib.models.Add(new Lib.Model { name = Path.GetFileNameWithoutExtension(path), prefab = g });
            }
            lib.models = lib.models.OrderBy(m => m.name, System.StringComparer.Ordinal).ToList();
            EditorUtility.SetDirty(lib);
            AssetDatabase.SaveAssets();
            Debug.Log("[Setup] library: " + lib.models.Count + " models");
        }

        static void Panel()
        {
            var p = Asset("Assets/Resources/UI/Panel.asset", ScriptableObject.CreateInstance<PanelSettings>);
            p.themeStyleSheet = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>("Assets/Resources/UI/Theme.tss");
            p.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            p.referenceResolution = new Vector2Int(1600, 900);
            p.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            p.match = 0.65f;
            p.sortingOrder = 10;
            p.clearColor = false;
            EditorUtility.SetDirty(p);
        }

        static void Sounds()
        {
            var a = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/AudioManager.asset")[0]);
            void Set(string name, int v)
            {
                var p = a.FindProperty(name);
                if (p != null)
                    p.intValue = v;
            }
            Set("m_DSPBufferSize", 512);
            Set("m_RequestedDSPBufferSize", 512);
            Set("m_RealVoiceCount", 48);
            Set("m_VirtualVoiceCount", 256);
            a.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>The game builds itself in code: the scene holds a camera, the look and the conductor.</summary>
        static void Scene()
        {
            var s = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var go = new GameObject("Camera") { tag = "MainCamera" };
            var c = go.AddComponent<Camera>();
            c.nearClipPlane = 0.06f;
            c.farClipPlane = 900;
            c.fieldOfView = 74;
            c.clearFlags = CameraClearFlags.Skybox;
            go.AddComponent<AudioListener>();
            var d = go.AddComponent<UniversalAdditionalCameraData>();
            d.renderPostProcessing = true;
            d.renderShadows = true;
            go.transform.position = new Vector3(0, 6, -34);
            var v = new GameObject("Look").AddComponent<Volume>();
            v.isGlobal = true;
            v.sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(Dir + "Look.asset");
            new GameObject("Game").AddComponent<Game>();
            RenderSettings.skybox = AssetDatabase.LoadAssetAtPath<Material>(Dir + "Materials/Sky.mat");
            EditorSceneManager.SaveScene(s, Main);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(Main, true) };
        }

        static void Icons()
        {
            Texture2D Pic(string n) => AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/Icons/{n}.png");
            var whole = Pic("icon");
            if (!whole)
                return;
            foreach (var t in new[] { NamedBuildTarget.Unknown, NamedBuildTarget.Standalone, NamedBuildTarget.iOS })
            {
                var sizes = t == NamedBuildTarget.Unknown ? new[] { 128 } : PlayerSettings.GetIconSizes(t, IconKind.Application);
                PlayerSettings.SetIcons(
                    t,
                    sizes.Select(_ => t == NamedBuildTarget.Standalone && Pic("icon_mac") ? Pic("icon_mac") : whole).ToArray(),
                    IconKind.Application
                );
            }
            foreach (var kind in PlayerSettings.GetSupportedIconKinds(NamedBuildTarget.Android))
            {
                var icons = PlayerSettings.GetPlatformIcons(NamedBuildTarget.Android, kind);
                foreach (var i in icons)
                {
                    if (i.maxLayerCount >= 3 && Pic("icon_back"))
                        i.SetTextures(Pic("icon_back"), Pic("icon_front"), Pic("icon_mono"));
                    else if (i.maxLayerCount == 2 && Pic("icon_back"))
                        i.SetTextures(Pic("icon_back"), Pic("icon_front"));
                    else
                        i.SetTexture(Pic("icon_round") ? Pic("icon_round") : whole);
                }
                PlayerSettings.SetPlatformIcons(NamedBuildTarget.Android, kind, icons);
            }
        }
    }

    /// <summary>How models and sounds come in, so that a new file is right from the start.</summary>
    public sealed class Imports : AssetPostprocessor
    {
        public override uint GetVersion() => 4;

        void OnPreprocessModel()
        {
            if (!assetPath.StartsWith("Assets/Art/Models/"))
                return;
            var i = (ModelImporter)assetImporter;
            i.materialImportMode = ModelImporterMaterialImportMode.None;
            i.importAnimation = false;
            i.animationType = ModelImporterAnimationType.None;
            i.importCameras = i.importLights = i.importBlendShapes = i.importVisibility = false;
            i.importNormals = ModelImporterNormals.Import;
            i.importTangents = ModelImporterTangents.None;
            i.isReadable = true;
            i.meshCompression = ModelImporterMeshCompression.Off;
            i.useFileScale = true;
            i.globalScale = 1;
            i.bakeAxisConversion = false;
            i.preserveHierarchy = true;
            i.addCollider = false;
            i.generateSecondaryUV = false;
            i.weldVertices = true;
            i.optimizeMeshVertices = i.optimizeMeshPolygons = true;
            i.sortHierarchyByName = false;
        }

        /// <summary>The exporter turns parts that hang three or more deep (eyes on a head on a body) by a quarter and moves them away. Our parts are only ever moved, never turned: undo it.</summary>
        static void Straighten(Transform root)
        {
            void Fix(Transform t, System.Collections.Generic.List<Vector3> way, Matrix4x4 was) // way: the right place of every ancestor in its parent; was: where the importer had put the parent
            {
                var now = was * Matrix4x4.TRS(t.localPosition, t.localRotation, t.localScale);
                var at = t.localPosition;
                if (way.Count > 1 && Quaternion.Angle(now.rotation, Quaternion.identity) > 1)
                {
                    var far = Vector3.zero;
                    for (int i = 0; i < way.Count - 1; i++)
                        far += way[i];
                    at = Quaternion.Inverse(now.rotation) * ((Vector3)now.GetColumn(3) - far) - way[^1];
                }
                way.Add(at);
                foreach (Transform c in t)
                    Fix(c, way, now);
                way.RemoveAt(way.Count - 1);
                t.localPosition = at;
                t.localRotation = Quaternion.identity;
            }
            foreach (Transform c in root)
                Fix(c, new System.Collections.Generic.List<Vector3>(), Matrix4x4.identity);
        }

        void OnPostprocessModel(GameObject g)
        {
            if (!assetPath.StartsWith("Assets/Art/Models/"))
                return;
            Straighten(g.transform);
            var m = AssetDatabase.LoadAssetAtPath<Material>("Assets/Settings/Materials/Prop.mat");
            if (m)
                context.DependsOnSourceAsset("Assets/Settings/Materials/Prop.mat");
            foreach (var r in g.GetComponentsInChildren<Renderer>(true))
            {
                if (m)
                    r.sharedMaterial = m;
                r.lightProbeUsage = LightProbeUsage.Off;
                r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            }
        }

        void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith("Assets/Resources/Audio/"))
                return;
            var i = (AudioImporter)assetImporter;
            bool music = Path.GetFileName(assetPath).StartsWith("mus_"),
                ambience = assetPath.Contains("ambience");
            i.loadInBackground = music;
            i.forceToMono = !music && !ambience;
            var s = i.defaultSampleSettings;
            s.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
            s.compressionFormat = AudioCompressionFormat.Vorbis;
            s.loadType = music || ambience ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
            s.quality = music ? 0.45f : 0.7f;
            s.preloadAudioData = !music;
            i.defaultSampleSettings = s;
        }
    }
}
